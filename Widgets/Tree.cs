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

        int currentY = area.Y;
        RenderNode(buffer, root, area, ref currentY, "", true, true);
    }

    private void RenderNode(CellBuffer buffer, TreeNode node, Rect area, ref int currentY, string prefix, bool isLast, bool isRoot)
    {
        if (currentY >= area.Bottom) return;

        // Draw current node
        string nodePrefix = isRoot ? "" : (isLast ? "└── " : "├── ");
        string text = prefix + nodePrefix + node.Label;
        
        buffer.SetText(area.X, currentY, text, style, area.Width);
        currentY++;

        if (!node.Expanded || node.Children.Count == 0) return;

        // Draw children
        string childPrefix = prefix + (isRoot ? "" : (isLast ? "    " : "│   "));
        for (int i = 0; i < node.Children.Count; i++)
        {
            RenderNode(buffer, node.Children[i], area, ref currentY, childPrefix, i == node.Children.Count - 1, false);
        }
    }
}
