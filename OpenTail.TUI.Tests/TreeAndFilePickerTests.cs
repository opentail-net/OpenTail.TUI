namespace OpenTail.TUI.Tests;

public class TreeTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
            rows[y] = sb.ToString();
        }
        return rows;
    }

    private static TreeNode BuildSample()
    {
        var root = new TreeNode("root");
        var child1 = new TreeNode("child1");
        var child2 = new TreeNode("child2");
        child1.Children.Add(new TreeNode("grandchild"));
        root.Children.Add(child1);
        root.Children.Add(child2);
        return root;
    }

    [Fact]
    public void Render_RootHasNoTreeGlyphPrefix()
    {
        var buffer = new CellBuffer(30, 10);

        new Tree(BuildSample()).Render(new Rect(0, 0, 30, 10), buffer);

        Assert.StartsWith("root", ToRows(buffer)[0]);
    }

    [Fact]
    public void Render_LastChild_UsesTheElbowGlyph()
    {
        var root = BuildSample();
        root.Children[0].Expanded = false; // collapse child1 so child2 lands on row 2
        var buffer = new CellBuffer(30, 10);

        new Tree(root).Render(new Rect(0, 0, 30, 10), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("└── child2", rows[2]); // second (last) top-level child
    }

    [Fact]
    public void Render_NonLastChild_UsesTheTeeGlyph()
    {
        var buffer = new CellBuffer(30, 10);

        new Tree(BuildSample()).Render(new Rect(0, 0, 30, 10), buffer);

        Assert.StartsWith("├── child1", ToRows(buffer)[1]);
    }

    [Fact]
    public void Render_CollapsedNode_HidesItsChildren()
    {
        var root = BuildSample();
        root.Children[0].Expanded = false; // collapse child1, which owns "grandchild"
        var buffer = new CellBuffer(30, 10);

        new Tree(root).Render(new Rect(0, 0, 30, 10), buffer);

        var allText = string.Join("\n", ToRows(buffer));
        Assert.DoesNotContain("grandchild", allText, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_StopsAtTheBottomOfTheArea_RatherThanOverflowing()
    {
        var root = BuildSample();
        var buffer = new CellBuffer(30, 2); // only room for 2 of the 4 rendered lines

        var exception = Record.Exception(() => new Tree(root).Render(new Rect(0, 0, 30, 2), buffer));

        Assert.Null(exception);
    }
}

public class FilePickerTests
{
    private static readonly FileEntry[] Entries =
    [
        new FileEntry("src", IsDirectory: true),
        new FileEntry("Program.cs", IsDirectory: false),
        new FileEntry("README.md", IsDirectory: false),
    ];

    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    [Fact]
    public void Render_Directory_HasTrailingSlash()
    {
        var buffer = new CellBuffer(20, 3);

        new FilePicker(Entries, selectedIndex: 0, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.StartsWith("src/", RowText(buffer, 0));
    }

    [Fact]
    public void Render_File_HasNoTrailingSlash()
    {
        var buffer = new CellBuffer(20, 3);

        new FilePicker(Entries, selectedIndex: 0, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 20, 3), buffer);

        Assert.StartsWith("Program.cs", RowText(buffer, 1));
    }

    [Fact]
    public void Render_Directory_UsesDirectoryStyleUnlessSelected()
    {
        var buffer = new CellBuffer(20, 3);
        var dirStyle = Style.Default.WithForeground(Color.Blue).WithBold();

        new FilePicker(Entries, selectedIndex: 1, Style.Default, Style.Default.WithReverse(), dirStyle)
            .Render(new Rect(0, 0, 20, 3), buffer);

        Assert.Equal(dirStyle, buffer[0, 0].Style); // "src" not selected here
    }

    [Fact]
    public void Render_NestedEntry_IsIndentedByDepth()
    {
        var nested = new[] { new FileEntry("nested.txt", false, Depth: 2) };
        var buffer = new CellBuffer(20, 1);

        new FilePicker(nested, 0, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 20, 1), buffer);

        Assert.StartsWith("    nested.txt", RowText(buffer, 0));
    }

    [Fact]
    public void HitTest_MatchesWhatRenderActuallyDraws()
    {
        var area = new Rect(0, 0, 20, 3);

        var index = FilePicker.HitTest(area, entryCount: Entries.Length, selectedIndex: 0, clickY: 1);

        Assert.Equal(1, index);
    }

    [Fact]
    public void HitTest_EmptyEntries_ReturnsNull()
    {
        Assert.Null(FilePicker.HitTest(new Rect(0, 0, 20, 3), entryCount: 0, selectedIndex: 0, clickY: 0));
    }
}
