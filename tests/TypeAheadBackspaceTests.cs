using System.Collections.Generic;
using ATSAccessibility.UI;
using Xunit;

namespace ATSAccessibility.Tests
{
    public class TypeAheadBackspaceTests
    {
        private static readonly string[] Items = { "Farm", "Field Kitchen", "Fishing Hut", "Forager" };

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
    }
}
