#if DEBUG
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Minimal loopback HTTP/1.1 server on a raw <see cref="TcpListener"/>: request line,
	/// Content-Length body, one response, connection close. Enough for curl. Loopback only; a dev
	/// tool, not hardened. Each request runs on a pool thread, so a long /wait does not block
	/// /speech or /health.
	/// </summary>
	internal sealed class DevHttpServer {
		public delegate string RequestHandler(string method, string path, string body);

		private readonly int _port;
		private readonly RequestHandler _handler;
		private TcpListener _listener;
		private Thread _thread;
		private volatile bool _running;

		public DevHttpServer(int port, RequestHandler handler) {
			_port = port;
			_handler = handler;
		}

		public void Start() {
			_listener = new TcpListener(IPAddress.Loopback, _port);
			_listener.Start();
			_running = true;
			_thread = new Thread(Loop) { IsBackground = true, Name = "ATSDevHttp" };
			_thread.Start();
		}

		private void Loop() {
			while (_running) {
				try {
					TcpClient client = _listener.AcceptTcpClient();
					ThreadPool.QueueUserWorkItem(_ => {
						try { Handle(client); } catch (Exception e) { Main.Log?.Warning("dev http: " + e.Message); } finally { try { client.Close(); } catch { } }
					});
				} catch (Exception e) {
					if (_running) Main.Log?.Warning("dev http accept: " + e.Message);
				}
			}
		}

		private void Handle(TcpClient client) {
			client.ReceiveTimeout = 15000;
			NetworkStream stream = client.GetStream();
			var data = new List<byte>();
			var buf = new byte[8192];

			int headerEnd = -1;
			while (headerEnd < 0) {
				int n = stream.Read(buf, 0, buf.Length);
				if (n <= 0) return;
				for (int i = 0; i < n; i++) data.Add(buf[i]);
				headerEnd = IndexOfHeaderEnd(data);
				if (data.Count > 1 << 20) { Write(stream, 400, "header too large\n"); return; }
			}

			string header = Encoding.ASCII.GetString(data.ToArray(), 0, headerEnd);
			string[] lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
			string[] requestLine = lines[0].Split(' ');
			string method = requestLine.Length > 0 ? requestLine[0] : "";
			string path = requestLine.Length > 1 ? requestLine[1] : "/";

			int contentLength = 0;
			foreach (string line in lines) {
				if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
					int.TryParse(line.Substring("Content-Length:".Length).Trim(), out contentLength);
				// A web page open in a browser on this machine can reach a loopback port. Browsers
				// always send Origin on such requests and curl never does, so refuse any that carry it,
				// and any addressed to a name other than this loopback port.
				else if (line.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase)) { Write(stream, 403, "requests from web pages are refused\n"); return; }
				else if (line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) {
					string host = line.Substring("Host:".Length).Trim();
					if (host != "127.0.0.1:" + _port && host != "localhost:" + _port) { Write(stream, 403, "unexpected Host\n"); return; }
				}
			}

			int bodyStart = headerEnd + 4;
			while (data.Count - bodyStart < contentLength) {
				int n = stream.Read(buf, 0, buf.Length);
				if (n <= 0) break;
				for (int i = 0; i < n; i++) data.Add(buf[i]);
			}
			int have = Math.Min(contentLength, data.Count - bodyStart);
			string body = have > 0 ? Encoding.UTF8.GetString(data.ToArray(), bodyStart, have) : "";

			string response;
			try { response = _handler(method, path, body) ?? ""; } catch (Exception e) { Write(stream, 500, "handler error: " + e + "\n"); return; }
			Write(stream, 200, response);
		}

		private static int IndexOfHeaderEnd(List<byte> d) {
			for (int i = 0; i + 3 < d.Count; i++)
				if (d[i] == 13 && d[i + 1] == 10 && d[i + 2] == 13 && d[i + 3] == 10) return i;
			return -1;
		}

		private static void Write(NetworkStream stream, int status, string body) {
			byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
			string reason = status == 200 ? "OK" : "ERROR";
			string head = "HTTP/1.1 " + status + " " + reason + "\r\n"
				+ "Content-Type: text/plain; charset=utf-8\r\n"
				+ "Content-Length: " + bodyBytes.Length + "\r\n"
				+ "Connection: close\r\n\r\n";
			byte[] headBytes = Encoding.ASCII.GetBytes(head);
			stream.Write(headBytes, 0, headBytes.Length);
			stream.Write(bodyBytes, 0, bodyBytes.Length);
			stream.Flush();
		}
	}
}
#endif
