using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI {
	/// <summary>
	/// The table/document emitter, built on graph primitives with no special composer: one Tab-stop of
	/// vertically-stacked REGIONS (each a Ctrl+arrow jump target and a context level, so entering one
	/// announces its title once via the path diff), rows navigated Up/Down with the column preserved,
	/// cells Left/Right. The table's framing rides the graph's own mechanisms:
	///  - column header on column change  = left/right EDGE LABELS (the destination column's header);
	///  - row name when off in a metadata column = vertical edge labels into non-primary cells;
	///  - the row itself = its PRIMARY (column 0) cell, the caller's own node; Enter and Backspace on
	///    any cell of the row do what they do on the primary, unless the cell has its own;
	///  - empty cells read the localized "blank".
	/// Emit rows in one region, then start the next; Finish() closes the last region. Raw mode
	/// underneath (explicit edges), so no auto positions.
	///
	/// Every cell is stamped with its column (0 = the primary). A table is for values the player
	/// reads and compares. A value the player changes does not go in a cell: a node that adjusts
	/// takes Left and Right for itself and would block the way between columns. Give such a value a
	/// line of its own, in a list or under a tree group. A switch takes Enter, not Left and Right,
	/// so it may be a cell.
	/// </summary>
	public sealed class GraphSheet {
		private readonly GraphBuilder _b;
		private readonly string _key;
		private int _regionIndex = -1;
		private bool _contextOpen;

		// Current region state. Row cells carry their LOGICAL column (sparse rows skip empty cells --
		// they aren't landable -- but vertical navigation still matches columns by logical number).
		private struct CellRef { public int Col; public ControlId Id; }

		private string[] _columns; // headers for cells 1..N (null = a plain list region)
		// The key is the same in every render, the object is not.
		private sealed class Table { public string Key; public int Rows; }
		private Table _table = new Table { Key = "" }; // the current region's rows so far
		private int _row = -1;
		private List<CellRef> _prevRowIds;
		private List<CellRef> _rowIds;
		private Func<string> _rowName; // the current row's primary label (for vertical edge labels)
		private Func<string> _prevRowName;
		private object _rowRef;        // the current row's domain object (identity keys), or null
		private Action _rowActivate;   // the primary's Enter/Backspace, inherited by the row's cells
		private Action _rowSecondary;

		public GraphSheet(GraphBuilder b, string keyPrefix) {
			_b = b;
			_key = keyPrefix;
		}

		/// <summary>Start a region: a Ctrl+arrow jump target and a context level ("Buy cart, table").
		/// <paramref name="columns"/> are the headers for the metadata cells (column 0 — the primary —
		/// has none); null/empty = a plain one-column list region.</summary>
		public GraphSheet Region(string label, string[] columns = null, string role = null) {
			CloseRegion();
			_regionIndex++;
			_b.SetRegion(_key + "reg:" + _regionIndex);
			if (!string.IsNullOrEmpty(label)) {
				_b.PushContext(label, role ?? (columns != null && columns.Length > 0 ? Loc.T("common.role.table") : null),
					positions: false);
				_contextOpen = true;
			}
			_columns = columns;
			_table = new Table { Key = _key + _regionIndex };
			return this;
		}

		/// <summary>One row: the interactive/primary cell's vtable plus the metadata cell values (their
		/// count should match the region's columns). Metadata cells are read-only text.
		/// <paramref name="rowRef"/> is the row's DOMAIN OBJECT (the good, the recipe, the save) and should
		/// be passed whenever rows can appear/vanish/reorder: keys derive from it, so a removed row's
		/// focus slides to a genuinely different identity and the differ announces the landing — index
		/// keys would silently rebadge the next row as "the same control". The primary additionally
		/// carries it as its reference (tier-1 follow when the row moves).
		///
		/// A class instance is keyed by reference identity, so two distinct objects never share a key
		/// however they compare. A string or a struct has no identity to follow: it is keyed by value,
		/// so two rows with equal strings or equal structs collide (the builder numbers the second,
		/// and its focus does not follow the row). Pass the game object itself, not its name.</summary>
		public GraphSheet Row(NodeVtable primary, object rowRef, params Func<string>[] cells) {
			BeginRow(primary, rowRef);
			if (cells != null)
				for (int i = 0; i < cells.Length; i++) {
					var v = cells[i];
					if (v == null) continue; // sparse: an empty logical column isn't landable
					EmitCell(new NodeVtable {
						ControlType = ControlTypes.Text,
						Announcements = new[] { GraphNodes.LabelPart(() => Blank(v?.Invoke())) },
						SearchText = _rowName, // type-ahead matches the row's name from any cell
					}, i + 1);
				}
			WireVertical();
			return this;
		}

		/// <summary>One row whose cells are nodes of their own: what the text cells of the other
		/// <see cref="Row(NodeVtable, object, Func{string}[])"/> can't have, such as details on Space.
		/// A null cell leaves its column empty. No cell takes Left and Right for itself; a switch,
		/// which takes Enter, may be one.</summary>
		public GraphSheet Row(NodeVtable primary, object rowRef, NodeVtable[] cells) {
			BeginRow(primary, rowRef);
			if (cells != null)
				for (int i = 0; i < cells.Length; i++) {
					var cell = cells[i];
					if (cell == null) continue;
					if (cell.SearchText == null) cell.SearchText = _rowName;
					EmitCell(cell, i + 1);
				}
			WireVertical();
			return this;
		}

		private void BeginRow(NodeVtable primary, object rowRef) {
			_rowRef = rowRef;
			_row++;
			_table.Rows++;
			_prevRowIds = _rowIds;
			_prevRowName = _rowName;
			_rowIds = new List<CellRef>();

			// The row's name for vertical edge labels = the primary's label (first announcement part).
			_rowName = primary.Announcements != null && primary.Announcements.Count > 0
				? primary.Announcements[0].Text : null;

			// The row IS its associated element: remember the primary's activations so every cell in
			// the row answers Enter/Backspace like the element itself (inherited in EmitCell).
			_rowActivate = primary.OnActivate;
			_rowSecondary = primary.OnSecondary;

			EmitCell(primary, 0);
		}

		/// <summary>A single full-width line (a lead row such as a total, a section note).</summary>
		public GraphSheet Line(NodeVtable vt) {
			BeginRow(vt, null);
			WireVertical();
			return this;
		}

		/// <summary>Close the final region. Call once after the last row.</summary>
		public void Finish() => CloseRegion();

		private void CloseRegion() {
			if (_contextOpen) { _b.PopContext(); _contextOpen = false; }
			// Rows chain across region boundaries: the last row of a region wires to the first of the
			// next as rows are emitted (the previous-row linkage carries across Region()).
			_columns = null;
		}

		private void EmitCell(NodeVtable vt, int col) {
			// A row is ONE logical thing spread across cells: Enter/Backspace on any cell trigger the
			// row's associated element (the column-0 primary) unless the cell defines its own — so
			// acting doesn't require walking back to column 0 first.
			if (col > 0) {
				if (vt.OnActivate == null) vt.OnActivate = _rowActivate;
				if (vt.OnSecondary == null) vt.OnSecondary = _rowSecondary;
			}
			if (_columns != null && _columns.Length > 0) {
				var cell = new Cell { Table = _table, Row = _table.Rows, Column = col + 1 };
				vt.Cell = cell;
				vt.Announcements = new List<NodeAnnouncement>(vt.Announcements ?? new NodeAnnouncement[0]) {
					new NodeAnnouncement(() => Place(cell), kind: AnnouncementKinds.Position),
				};
			}
			vt.Column = col; // tabular position — the engine preserves it across row-vanish/type-ahead jumps
			// DATA rows join this sheet's landing group (the general row-vanish rule: land on a
			// neighbouring row of the same list, never a lead line/header/another panel). Static
			// lines (a lead total, trailing action rows, empty messages) stay out.
			if (_rowRef != null) vt.LandGroup = _key;

			// Identity keys when the row has a domain object: stable across reorders/removals (the
			// primary also carries the reference for tier-1 follow); positional only for static lines.
			object skey = _rowRef != null
				? new RowCellKey(_key, _rowRef, col)
				: (object)(_key + "r" + _row + "c" + col);
			var id = _rowRef != null && col == 0
				? ControlId.Referenced(_rowRef, skey) : ControlId.Structural(skey);
			_b.AddNode(id, vt);

			// Left/right to the nearest EMITTED cell (sparse rows skip empty columns), labeled with the
			// destination column's header (none onto the primary, whose full readout identifies it).
			if (_rowIds.Count > 0) {
				var left = _rowIds[_rowIds.Count - 1];
				_b.Connect(id, GraphDir.Left, left.Id, left.Col == 0 ? null : Header(left.Col));
				_b.Connect(left.Id, GraphDir.Right, id, Header(col));
			}
			_rowIds.Add(new CellRef { Col = col, Id = id });
		}

		private sealed class Cell {
			public Table Table;
			public int Row, Column;
		}

		/// <summary>The node a move being announced came from (the navigator sets it), or null.</summary>
		internal static GraphNode From;

		// Where the cell is: only what the move changed, the row going down and the column going
		// across. Both on arriving from elsewhere.
		private static string Place(Cell cell) {
			var from = From?.Vtable.Cell as Cell;
			bool here = from != null && from.Table.Key == cell.Table.Key;
			string row = here && from.Row == cell.Row ? null : Loc.T("common.nav.row", new { number = cell.Row });
			string column = here && from.Column == cell.Column ? null : Loc.T("common.nav.column", new { number = cell.Column });
			return row == null ? column : column == null ? row : row + ", " + column;
		}

		// Vertical edges between the completed row and the previous one: the same LOGICAL column where
		// both rows have it, else the other row's primary (sparse/ragged rows never dead-end). Labels
		// name the destination ROW when landing off-primary (so you know which row you're in without
		// the full readout); landings on column 0 stay unlabeled -- the primary's parts read the row.
		private void WireVertical() {
			if (_prevRowIds == null || _prevRowIds.Count == 0) return;

			foreach (var cell in _rowIds) {
				bool matched = HasCol(_prevRowIds, cell.Col);
				_b.Connect(cell.Id, GraphDir.Up, FindAt(_prevRowIds, cell.Col),
					matched && cell.Col > 0 ? Text(_prevRowName) : null);
			}
			foreach (var cell in _prevRowIds) {
				bool matched = HasCol(_rowIds, cell.Col);
				_b.Connect(cell.Id, GraphDir.Down, FindAt(_rowIds, cell.Col),
					matched && cell.Col > 0 ? Text(_rowName) : null);
			}
		}

		private static ControlId FindAt(List<CellRef> row, int col) {
			foreach (var c in row) if (c.Col == col) return c.Id;
			return row[0].Id; // fall to the row's primary
		}

		private static bool HasCol(List<CellRef> row, int col) {
			foreach (var c in row) if (c.Col == col) return true;
			return false;
		}

		private string Header(int col)
			=> _columns != null && col - 1 >= 0 && col - 1 < _columns.Length ? _columns[col - 1] : null;

		private static string Text(Func<string> f) => f?.Invoke();

		// A cell of a row keyed by its domain object: the sheet's prefix, the object, and the column.
		// The object compares by reference (see Row), except strings and structs, which compare by value.
		private sealed class RowCellKey: IEquatable<RowCellKey> {
			private readonly string _prefix;
			private readonly object _row;
			private readonly int _col;
			private readonly bool _byValue;

			public RowCellKey(string prefix, object row, int col) {
				_prefix = prefix;
				_row = row;
				_col = col;
				_byValue = row is string || row is ValueType;
			}

			public bool Equals(RowCellKey other) {
				if (other == null || _col != other._col || _prefix != other._prefix) return false;
				return _byValue ? Equals(_row, other._row) : ReferenceEquals(_row, other._row);
			}

			public override bool Equals(object obj) => Equals(obj as RowCellKey);

			public override int GetHashCode() {
				int h = _byValue ? _row.GetHashCode() : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_row);
				return (h * 31 + _col) * 31 + (_prefix?.GetHashCode() ?? 0);
			}

			public override string ToString() => _prefix + "row(" + _row + ")c" + _col;
		}

		private static string Blank(string v) => string.IsNullOrWhiteSpace(v) ? Loc.T("common.value.blank") : v;
	}
}
