using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// Small node helpers for the sections of a building panel: lines and choices that stand on a
	/// game object (a slot, a state) rather than on one control, and the wording of goods.
	/// </summary>
	public static class BuildingNodes {
		/// <summary>The identity of a node that stands for one part of a game object (a recipe's
		/// priority line, a storage's good): focus follows the object. <paramref name="part"/>
		/// tells the nodes of one object apart.
		///
		/// The object is inside the key, compared by reference, and the id carries no reference of
		/// its own: the graph resolves a referenced id to the first node holding that reference,
		/// so several nodes sharing one object as their reference would all collapse onto the
		/// first of them.</summary>
		public static ControlId Id(object owner, string part) => ControlId.Structural(new PartKey(owner, part));

		/// <summary>A read-only line that belongs to a game object (a slot, a model), read live.
		/// Skipped while the text is empty.</summary>
		public static NodeVtable Line(this GraphBuilder b, object owner, string part, Func<string> text) {
			if (owner == null || string.IsNullOrWhiteSpace(text())) return new NodeVtable { Announcements = new List<NodeAnnouncement>() };
			var node = GraphNodes.Text(text);
			node.SearchText = text;
			b.AddItem(Id(owner, part), node);
			return node;
		}

		/// <summary>One of several buttons of which the game keeps exactly one picked (a camp's
		/// cutting modes): its name, "selected" on the picked one. Enter clicks it.</summary>
		public static NodeVtable Choice(this GraphBuilder b, Component button, Func<bool> selected, Func<string> label)
			=> b.Add(button, () => {
				var node = ControlNodes.Tab(button, selected, label);
				node.ControlType = ControlTypes.RadioButton;
				return node;
			});

		/// <summary>Make Enter on a node press a control and then say what came of it, for a
		/// button whose effect shows elsewhere in the panel (Upgrade, Stop, a fuel rod going in).
		/// A press the game refuses says "Unavailable" and nothing more.</summary>
		public static NodeVtable Saying(this NodeVtable node, Component control, Func<string> result, ClickModifier modifier = ClickModifier.None, bool secondary = false) {
			Action press = () => {
				if (!Press.Left(control, modifier)) { ControlNodes.Refuse(); return; }
				string text = result();
				if (!string.IsNullOrWhiteSpace(text)) Tts.Speak(text, interrupt: true);
			};
			if (secondary) node.OnSecondary = press;
			else node.OnActivate = press;
			return node;
		}

		/// <summary>A good's own name, without its amount.</summary>
		public static string Name(Good good) {
			var model = good.IsNone() ? null : MB.Settings.GetGood(good.name);
			return model != null ? model.displayName.Text : null;
		}

		/// <summary>"3 Planks", with the good's own name.</summary>
		public static string Amount(Good good) => GameData.Amount(good.amount, Name(good));

		/// <summary>"label: value". Null when the value is empty.</summary>
		public static string Fact(string label, string value)
			=> string.IsNullOrWhiteSpace(value) ? null : Loc.T("buildings.fact", new { label, value });

		// One part of one object: equal only for the same object (by reference) and the same part.
		private sealed class PartKey: IEquatable<PartKey> {
			private readonly object _owner;
			private readonly string _part;

			public PartKey(object owner, string part) {
				_owner = owner;
				_part = part;
			}

			public bool Equals(PartKey other) => other != null && ReferenceEquals(_owner, other._owner) && _part == other._part;
			public override bool Equals(object obj) => Equals(obj as PartKey);
			public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_owner) * 31 + (_part?.GetHashCode() ?? 0);
			public override string ToString() => "buildings:" + _part + "(" + _owner + ")";
		}
	}
}
