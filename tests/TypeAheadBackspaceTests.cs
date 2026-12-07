using System.Collections.Generic;
using ATSAccessibility.UI;
using Xunit;

namespace ATSAccessibility.Tests
{
    public class TypeAheadBackspaceTests
    {
        private static readonly string[] Items = { "Farm", "Field Kitchen", "Fishing Hut", "Forager" };
        private static readonly string[] Menu = { "Play", "Options", "Quit" };

        private static (TypeAheadSearch search, List<int> landed) Make()
        {
            var search = new TypeAheadSearch();
            var landed = new List<int>();
            return (search, landed);
        }

        private static void Type(TypeAheadSearch search, List<int> landed, string text)
        {
            foreach (char c in text)
            {
                search.AddChar(c);
                search.Search(Items.Length, i => Items[i], landed.Add);
            }
        }

        [Fact]
        public void BackspaceSearchesTheShorterTextAfresh()
        {
            var (search, landed) = Make();
            Type(search, landed, "fis");
            Assert.Equal(2, landed[landed.Count - 1]); // Fishing Hut
            Assert.True(search.Backspace());
            Assert.Equal("fi", search.Buffer);
            search.Search(Items.Length, i => Items[i], landed.Add);
            Assert.Equal(1, landed[landed.Count - 1]); // Field Kitchen: first starting with "fi"
        }

        [Fact]
        public void ARepeatedLetterIsOneLetterToTakeOff()
        {
            // "f", "f" steps through the matches of "f": the buffer holds one letter, so one
            // Backspace ends the search.
            var (search, landed) = Make();
            Type(search, landed, "ff");
            Assert.Equal("f", search.Buffer);
            Assert.False(search.Backspace());
        }

        [Fact]
        public void BackspaceOnTheLastLetterLeavesNothingToSearch()
        {
            var (search, landed) = Make();
            Type(search, landed, "f");
            Assert.False(search.Backspace());
            Assert.False(search.IsSearchActive);
            Assert.False(search.HasBuffer);
        }
    
        [Fact]
        public void ALetterThatMatchesNothingIsDroppedAndTheSearchStays()
        {
            var search = new TypeAheadSearch();
            var landed = new List<int>();
            var missed = new List<string>();
            search.OnNoMatch = missed.Add;
            foreach (char c in "fix")
            {
                search.AddChar(c);
                search.Search(Items.Length, i => Items[i], landed.Add);
            }
            Assert.Equal(1, landed[landed.Count - 1]);    // still on Field Kitchen, where "fi" landed
            Assert.Equal("fix", missed[missed.Count - 1]); // "fix, no match"
            Assert.Equal("fi", search.Buffer);
            Assert.True(search.IsSearchActive);
        }

        [Fact]
        public void TypingAWordThatIsNotThereNeverWanders()
        {
            // "credits" at the main menu: "it" would match Quit if each failure started anew.
            var search = new TypeAheadSearch();
            var landed = new List<int>();
            var missed = new List<string>();
            search.OnNoMatch = missed.Add;
            foreach (char c in "credits")
            {
                search.AddChar(c);
                search.Search(Menu.Length, i => Menu[i], landed.Add);
            }
            Assert.Empty(landed);
            Assert.Equal("credits", missed[missed.Count - 1]);
        }

        [Fact]
        public void BackspaceTakesTheUnmatchedLettersOffFirst()
        {
            var search = new TypeAheadSearch();
            var landed = new List<int>();
            search.OnNoMatch = _ => { };
            foreach (char c in "fixy")
            {
                search.AddChar(c);
                search.Search(Items.Length, i => Items[i], landed.Add);
            }
            Assert.True(search.Backspace());
            Assert.True(search.HasUnmatched);              // "fix"
            Assert.True(search.Backspace());
            Assert.False(search.HasUnmatched);             // "fi", on the hit
            Assert.Equal("fi", search.Typed);
        }
    }
}
