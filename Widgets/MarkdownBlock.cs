namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using OpenTail.TUI.Core;

public sealed class MarkdownBlock(
    string markdownText,
    Style defaultStyle = default,
    Style? headerStyle = null,
    Style? boldStyle = null,
    Style? listStyle = null,
    Style? linkStyle = null) : IWidget
{
    private enum SegmentKind { Plain, Bold, Link }

    private readonly record struct InlineSegment(SegmentKind Kind, string Text, string? Url);

    private static readonly Regex Tokenizer = new(@"(\*\*.*?\*\*|\[[^\]]*\]\([^)]*\))", RegexOptions.Compiled);
    private static readonly Regex LinkSyntax = new(@"^\[([^\]]*)\]\(([^)]*)\)$", RegexOptions.Compiled);

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(markdownText))
            return;

        var hStyle = headerStyle ?? defaultStyle.WithBold().WithForeground(Color.Cyan);
        var bStyle = boldStyle ?? defaultStyle.WithBold();
        var lStyle = listStyle ?? defaultStyle.WithForeground(Color.Yellow);
        var linkSt = linkStyle ?? defaultStyle.WithForeground(Color.Blue);

        ForEachLine(area, (line, isHeader, isListItem, x, y) =>
        {
            if (isHeader)
            {
                buffer.SetText(area.X, y, line, hStyle, area.Width);
                return;
            }

            if (isListItem)
                buffer.SetText(x - 2, y, "-", lStyle, 1);

            WalkInline(line, x, y, area.Right, (segment, rect) =>
            {
                switch (segment.Kind)
                {
                    case SegmentKind.Bold:
                        buffer.SetText(rect.X, rect.Y, segment.Text, bStyle, rect.Width);
                        break;
                    case SegmentKind.Link:
                        new Link(segment.Text, linkSt).Render(rect, buffer);
                        break;
                    default:
                        buffer.SetText(rect.X, rect.Y, segment.Text, defaultStyle, rect.Width);
                        break;
                }
            });
        });
    }

    /// <summary>Every link's on-screen rect and target URL for <paramref name="area"/> — walks
    /// the exact same line-wrap and inline-token logic <see cref="Render"/> uses, so a click
    /// always agrees with what's actually drawn.</summary>
    public IReadOnlyList<(Rect Area, string Url)> FindLinks(Rect area)
    {
        var links = new List<(Rect, string)>();
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(markdownText))
            return links;

        ForEachLine(area, (line, isHeader, _, x, y) =>
        {
            if (isHeader) return;

            WalkInline(line, x, y, area.Right, (segment, rect) =>
            {
                if (segment.Kind == SegmentKind.Link)
                    links.Add((rect, segment.Url!));
            });
        });

        return links;
    }

    /// <summary>The URL under a click, or null if it missed every link. A thin convenience
    /// wrapper over <see cref="FindLinks"/> for callers that just want "what did they click."</summary>
    public string? HitTest(Rect area, int clickX, int clickY)
    {
        foreach (var (linkArea, url) in FindLinks(area))
        {
            if (Link.HitTest(linkArea, clickX, clickY))
                return url;
        }

        return null;
    }

    private void ForEachLine(Rect area, Action<string, bool, bool, int, int> visit)
    {
        var lines = markdownText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var y = area.Y;

        foreach (var rawLine in lines)
        {
            if (y >= area.Bottom) break;

            if (rawLine.StartsWith('#'))
            {
                visit(rawLine, true, false, area.X, y);
            }
            else if (rawLine.TrimStart().StartsWith("- "))
            {
                var indent = rawLine.IndexOf('-');
                var text = rawLine[(indent + 1)..].TrimStart();
                visit(text, false, true, area.X + indent + 2, y);
            }
            else
            {
                visit(rawLine, false, false, area.X, y);
            }

            y++;
        }
    }

    private static void WalkInline(string text, int x, int y, int maxRight, Action<InlineSegment, Rect> visit)
    {
        var currentX = x;
        foreach (var token in Tokenizer.Split(text))
        {
            if (currentX >= maxRight || string.IsNullOrEmpty(token))
                continue;

            var segment = ParseToken(token);
            var width = TextWidth.MeasureText(segment.Text);
            var remaining = maxRight - currentX;
            var drawnWidth = Math.Min(remaining, width);

            visit(segment, new Rect(currentX, y, drawnWidth, 1));
            currentX += drawnWidth;
        }
    }

    private static InlineSegment ParseToken(string token)
    {
        if (token.StartsWith("**") && token.EndsWith("**") && token.Length >= 4)
            return new InlineSegment(SegmentKind.Bold, token[2..^2], null);

        var linkMatch = LinkSyntax.Match(token);
        if (linkMatch.Success)
            return new InlineSegment(SegmentKind.Link, linkMatch.Groups[1].Value, linkMatch.Groups[2].Value);

        return new InlineSegment(SegmentKind.Plain, token, null);
    }
}
