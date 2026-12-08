using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// Small helpers for the sections of a building panel: lines that stand on a game object (a
	/// slot, a state) rather than on one control, and the game's box around a list of slots.
	/// </summary>
	public static class BuildingNodes {
		/// <summary>The identity of a node that stands for one part of a game object (a recipe's
		/// priority line, a storage's good): focus follows the object. <paramref name="part"/>
		/// tells the nodes of one object apart.
		///
		/// The object is inside the key, compared by reference, so the node's identity is this
		/// object and this part of it.</summary>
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

		/// <summary>The object a part of the panel sits in. Null for no part.</summary>
		public static Component Parent(Component part) => part != null ? part.transform.parent : null;

		/// <summary>The game's box that holds a list of slots (it carries the header the section is
		/// named by), for <see cref="SectionList.Add"/>'s last argument.</summary>
		public static Component PanelOf<T>(IList<T> slots) where T : Component
			=> slots == null || slots.Count == 0 ? null : Parent(Parent(slots[0]));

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
