namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using OpenTail.TUI.Core;

public sealed class TreeNode(string label)
{
    public string Label { get; } = label;
    public List<TreeNode> Children { get; } = new();
    public bool Expanded { get; set; } = true;
}

public sealed class Tree(
    TreeNode root,
    Style style = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        // An explicit stack instead of recursion. The depth of a tree is not limited by the screen, and recursing once per level
        // could overflow the call stack on a very deep tree. Rows are drawn in the same order as before: a node, then its
        // children in turn.
        var pending = new Stack<(TreeNode Node, string Prefix, bool IsLast, bool IsRoot)>();
        pending.Push((root, string.Empty, true, true));

        var row = area.Y;
        while (pending.Count > 0 && row < area.Bottom)
        {
            var (node, prefix, isLast, isRoot) = pending.Pop();

            var nodePrefix = isRoot ? string.Empty : (isLast ? "└── " : "├── ");
            buffer.SetText(area.X, row, prefix + nodePrefix + node.Label, style, area.Width);
            row++;

            if (!node.Expanded || node.Children.Count == 0)
                continue;

            // Pushed last to first, so the first child is the next node popped.
            var childPrefix = prefix + (isRoot ? string.Empty : (isLast ? "    " : "│   "));
            for (var i = node.Children.Count - 1; i >= 0; i--)
                pending.Push((node.Children[i], childPrefix, i == node.Children.Count - 1, false));
        }
    }
}
