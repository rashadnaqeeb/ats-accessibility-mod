using System;

namespace ATSAccessibility.Audio {
	/// <summary>
	/// Reads an uncompressed PCM WAV file (8, 16, 24 or 32 bit) into floats between -1 and 1,
	/// interleaved by channel, the way Unity's <c>AudioClip.SetData</c> takes them. Chunks other
	/// than "fmt " and "data" are skipped. Kept free of Unity so it can be tested.
	/// </summary>
	internal sealed class WavFile {
		public int Channels { get; }
		public int SampleRate { get; }
		/// <summary>Interleaved samples, <see cref="Channels"/> per frame.</summary>
		public float[] Samples { get; }
		public int Frames => Samples.Length / Channels;

		private WavFile(int channels, int sampleRate, float[] samples) {
			Channels = channels;
			SampleRate = sampleRate;
			Samples = samples;
		}

		/// <summary>The sound in a WAV file's bytes. Throws <see cref="FormatException"/> for
		/// anything that is not uncompressed PCM.</summary>
		public static WavFile Parse(byte[] bytes) {
			if (bytes == null || bytes.Length < 12 || Tag(bytes, 0) != "RIFF" || Tag(bytes, 8) != "WAVE")
				throw new FormatException("not a WAV file");
			int channels = 0, rate = 0, bits = 0;
			int at = 12;
			while (at + 8 <= bytes.Length) {
				string tag = Tag(bytes, at);
				int size = BitConverter.ToInt32(bytes, at + 4);
				int body = at + 8;
				if (size < 0 || body + size > bytes.Length) size = bytes.Length - body; // a truncated last chunk
				if (tag == "fmt ") {
					if (size < 16) throw new FormatException("short fmt chunk");
					int format = BitConverter.ToUInt16(bytes, body);
					channels = BitConverter.ToUInt16(bytes, body + 2);
					rate = BitConverter.ToInt32(bytes, body + 4);
					bits = BitConverter.ToUInt16(bytes, body + 14);
					// 0xFFFE is WAVE_FORMAT_EXTENSIBLE, which wraps PCM the same way.
					if (format != 1 && format != 0xFFFE) throw new FormatException("not PCM (format " + format + ")");
				} else if (tag == "data") {
					if (channels <= 0 || rate <= 0) throw new FormatException("data before fmt");
					return new WavFile(channels, rate, Decode(bytes, body, size, bits, channels));
				}
				at = body + size + (size & 1); // chunks are padded to an even length
			}
			throw new FormatException("no data chunk");
		}

		private static float[] Decode(byte[] bytes, int start, int size, int bits, int channels) {
			int width = bits / 8;
			if (width < 1 || width > 4 || bits % 8 != 0) throw new FormatException(bits + "-bit samples");
			int count = size / width / channels * channels;
			var samples = new float[count];
			for (int i = 0; i < count; i++) {
				int p = start + i * width;
				switch (width) {
					case 1: samples[i] = (bytes[p] - 128) / 128f; break;
					case 2: samples[i] = BitConverter.ToInt16(bytes, p) / 32768f; break;
					case 3: samples[i] = ((bytes[p] << 8 | bytes[p + 1] << 16 | bytes[p + 2] << 24) >> 8) / 8388608f; break;
					default: samples[i] = BitConverter.ToInt32(bytes, p) / 2147483648f; break;
				}
			}
			return samples;
		}

		private static string Tag(byte[] bytes, int at)
			=> new string(new[] { (char)bytes[at], (char)bytes[at + 1], (char)bytes[at + 2], (char)bytes[at + 3] });
	}
}
