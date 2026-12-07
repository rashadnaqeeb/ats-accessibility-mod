using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ATSAccessibility.Map.Scanner;
using ATSAccessibility.Screens;
using ATSAccessibility.Screens.Mod;
using ATSAccessibility.Settings;
using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>The settings menu over a live tree: every kind of setting read, changed, saved and
	/// loaded, a tree that changes while open, and a reset that says what it clears.</summary>
	public class ModSettingsTests: IDisposable {
		private readonly string _dir = Path.Combine(Path.GetTempPath(), "ats-settings-" + Guid.NewGuid().ToString("N"));
		private readonly HashSet<ControlId> _expanded = new HashSet<ControlId>();

		private BoolSetting _bool;
		private IntSetting _int;
		private ChoiceSetting _choice;
		private StringSetting _text, _hidden;
		private NullableBoolSetting _inheritBool;
		private NullableIntSetting _inheritInt;
		private NullableChoiceSetting _inheritChoice;

		public ModSettingsTests() {
			Tts.Spoken.Clear();
			ScreenManager.Current = new TestHost();
			Load();
		}

		public void Dispose() {
			ModSettings.Reset();
			if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
		}

		// Register the tree and read the file, as the module does at load.
		private void Load() {
			ModSettings.Reset();
			var choices = new[] { new Choice("a", "A"), new Choice("b", "B") };
			var cat = new CategorySetting("cat", "Cat");
			cat.Add(_bool = new BoolSetting("bool", "Bool", false));
			cat.Add(_int = new IntSetting("int", "Int", 50, 0, 100, 5));
			cat.Add(_choice = new ChoiceSetting("choice", "Choice", choices, "a"));
			cat.Add(_text = new StringSetting("text", "Text"));
			cat.Add(_hidden = new StringSetting("hidden", "Custom things") { Hidden = true });
			cat.Add(_inheritBool = new NullableBoolSetting("ibool", "IBool", _bool));
			cat.Add(_inheritInt = new NullableIntSetting("iint", "IInt", _int, 0, 100, 5));
			cat.Add(_inheritChoice = new NullableChoiceSetting("ichoice", "IChoice", choices) { ResolveInherited = () => _choice.ValueId });
			ModSettings.Root.Add(cat);
			ModSettings.Initialize(_dir);
		}

		private static CategorySetting Cat => ModSettings.Root.Get<CategorySetting>("cat");

		// What the menu holds, as spoken, with every group open.
		private List<GraphNode> Nodes() {
			GraphRender render = null;
			for (int size = -1; size != _expanded.Count;) {
				size = _expanded.Count;
				var b = new GraphBuilder(_expanded);
				foreach (var s in SettingNodes.Ordered(ModSettings.Root)) SettingNodes.Emit(b, s, "set:");
				render = b.Build();
				foreach (var n in render.Order) if (n.Expandable) _expanded.Add(n.Id);
			}
			return render.Order;
		}

		private static string Say(GraphNode node)
			=> string.Join(", ", node.Vtable.Announcements.Select(a => a.Text()).Where(t => !string.IsNullOrEmpty(t)));

		private List<string> Lines() => Nodes().Select(Say).ToList();
		private GraphNode Node(string label) => Nodes().First(n => Say(n) == label || Say(n).StartsWith(label + ", "));

		[Fact]
		public void EveryKindReadsItsNameAndValue() {
			Assert.Equal(new[] {
				"Cat", "Bool, common.value.off", "Int, 50", "Choice, A", "Text, common.value.blank",
				"IBool, mod.value.inherited(common.value.off)", "IInt, mod.value.inherited(50)", "IChoice, mod.value.inherited(A)",
			}, Lines());
		}

		[Fact]
		public void EveryKindChangesThroughItsNodeAndSurvivesARestart() {
			Node("Bool").Vtable.OnActivate();
			Node("Int").Vtable.OnAdjust(1, false);
			Node("Int").Vtable.OnAdjust(1, true);
			Node("Choice").Vtable.OnActivate();
			Assert.Equal(0, ChoiceSubmenuScreen.Current);
			ChoiceSubmenuScreen.Select(1);
			Node("Text").Vtable.OnActivate();
			ScanPromptScreen.Commit("hello");
			Node("IBool").Vtable.OnActivate();
			Node("IInt").Vtable.OnAdjust(-1, false);
			Node("IChoice").Vtable.OnActivate();
			Assert.Equal(3, ChoiceSubmenuScreen.Options.Count); // inherit first
			Assert.Equal(0, ChoiceSubmenuScreen.Current);
			ChoiceSubmenuScreen.Select(1);

			Load();
			Assert.Equal(new[] {
				"Cat", "Bool, common.value.on", "Int, 80", "Choice, B", "Text, hello",
				"IBool, mod.value.overridden(common.value.off)", "IInt, mod.value.overridden(75)", "IChoice, mod.value.overridden(A)",
			}, Lines());
		}

		[Fact]
		public void NumbersStopAtTheirLimits() {
			for (int i = 0; i < 5; i++) Node("Int").Vtable.OnAdjust(1, true);
			Assert.Equal(100, _int.Value);
			for (int i = 0; i < 9; i++) Node("Int").Vtable.OnAdjust(-1, true);
			Assert.Equal(0, _int.Value);
		}

		[Fact]
		public void BackspaceMakesAnOverrideInheritAgain() {
			_inheritBool.SetExplicit(true);
			_inheritInt.SetExplicit(5);
			_inheritChoice.SetExplicit("b");
			foreach (var label in new[] { "IBool", "IInt", "IChoice" }) Node(label).Vtable.OnSecondary();
			Assert.False(_inheritBool.IsOverridden || _inheritInt.IsOverridden || _inheritChoice.IsOverridden);
		}

		[Fact]
		public void TheMenuFollowsATreeThatChangesWhileOpen() {
			Assert.DoesNotContain("New, common.value.on", Lines());
			string name = "Group one";
			var added = new CategorySetting("g1", "") { LabelProvider = () => name };
			added.Add(new BoolSetting("x", "New"));
			Cat.Add(added);
			Assert.Contains("Group one", Lines());
			Assert.Contains("New, common.value.on", Lines());
			name = "Renamed";
			Assert.Contains("Renamed", Lines());
			Cat.Remove(added);
			Assert.DoesNotContain("Renamed", Lines());
		}

		[Fact]
		public void HiddenAndEmptyPartsAreLeftOut() {
			bool show = false;
			Cat.Add(new BoolSetting("sometimes", "Sometimes") { VisibleWhen = () => show });
			var empty = new CategorySetting("empty", "Empty");
			empty.Add(new StringSetting("state", "State") { Hidden = true });
			Cat.Add(empty);
			Assert.DoesNotContain(Lines(), l => l.StartsWith("Sometimes") || l == "Empty" || l.StartsWith("Custom things"));
			show = true;
			Assert.Contains("Sometimes, common.value.on", Lines());
		}

		[Fact]
		public void ALoneEnabledSwitchReadsAsItsCategory() {
			var role = new CategorySetting("role", "Role");
			role.Add(new BoolSetting("enabled", "Announce", false));
			Cat.Add(role);
			Assert.Contains("Role, common.value.off", Lines());
			Assert.DoesNotContain("Role", Lines());
		}

		[Fact]
		public void ActionSettingsRunAndSayTheirValue() {
			int ran = 0;
			Cat.Add(new ActionSetting("go", "Go", run: () => ran++));
			Cat.Add(new ActionSetting("pick", "Pick", run: () => ran++) { Value = () => "Nora" });
			Node("Go").Vtable.OnActivate();
			Node("Pick").Vtable.OnActivate();
			Assert.Equal(2, ran);
			Assert.Contains("Pick, Nora", Lines());
		}

		[Fact]
		public void ResetNamesWhatItClearsHiddenStateIncluded() {
			SettingsReset.Ask("Cat", Cat);
			Assert.Null(ScreenManager.Current.Child);
			Assert.Equal("! mod.reset.nothing(Cat)", Tts.Spoken.Single());

			_bool.Set(true);
			_hidden.Set("{}");
			SettingsReset.Ask("Cat", Cat);
			var b = new GraphBuilder();
			ScreenManager.Current.Child.Build(b);
			var nodes = b.Build().Order;
			Assert.Equal("mod.reset.list(Bool; Custom things)", Say(nodes[0]));
			nodes[1].Vtable.OnActivate();
			Assert.True(_bool.IsDefault && _hidden.IsDefault);
			Assert.Null(ScreenManager.Current.Child);
			Assert.Equal("! mod.reset.done(Cat)", Tts.Spoken.Last());
		}

		[Fact]
		public void ALabelThatIsAStringKeyIsResolved()
			=> Assert.Equal("A known string", new StringSetting("state", "known.key") { Hidden = true }.Label);

		[Fact]
		public void ResetOfSeveralCategoriesSaysWhereEachSettingIs() {
			_bool.Set(true);
			var other = new CategorySetting("other", "Other");
			ModSettings.Root.Add(other);
			Assert.Equal(new[] { "Cat, Bool" }, SettingsReset.Changed(new Setting[] { Cat, other }));
		}
	}

	public class ReleaseVersionTests {
		[Theory]
		[InlineData("1.7.1", "1.7", true)]
		[InlineData("1.10", "1.9", true)]
		[InlineData("v2.0.1", "2.0.0", true)]
		[InlineData("2.0", "2.0.0", false)]
		[InlineData("1.8.0", "2.0.0", false)]
		[InlineData("2.0.0-beta", "2.0.0", false)]
		[InlineData("latest", "2.0.0", null)]
		public void ComparesByNumber(string latest, string current, bool? newer)
			=> Assert.Equal(newer, ReleaseVersion.IsNewer(latest, current));

		[Fact]
		public void ReadsTheTag() {
			Assert.Equal("1.8.0", ReleaseVersion.FromRelease("{\"url\":\"x\",\"tag_name\": \"v1.8.0\"}"));
			Assert.Null(ReleaseVersion.FromRelease("{}"));
		}
	}
}
