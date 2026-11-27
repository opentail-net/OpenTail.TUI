namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using OpenTail.TUI.Core;

public sealed class CodeBlock(
    string code,
    Style defaultStyle = default,
    Style? stringStyle = null,
    Style? numberStyle = null,
    Style? keywordStyle = null) : IWidget
{
    private static readonly Regex Tokenizer = new(
        @"(?<String>""(?:\\.|[^""\\])*"")|(?<Number>\b-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b)|(?<Keyword>\b(?:true|false|null)\b)|(?<Other>[^""\d\w]+|\w+)", 
        RegexOptions.Compiled);

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(code))
            return;

        var strStyle = stringStyle ?? defaultStyle.WithForeground(Color.Green);
        var numStyle = numberStyle ?? defaultStyle.WithForeground(Color.Yellow);
        var kwStyle = keywordStyle ?? defaultStyle.WithForeground(Color.Blue);

        var spans = new List<Span>();
        foreach (Match match in Tokenizer.Matches(code))
        {
            if (match.Groups["String"].Success)
            {
                spans.Add(new Span(match.Value, strStyle));
            }
            else if (match.Groups["Number"].Success)
            {
                spans.Add(new Span(match.Value, numStyle));
            }
            else if (match.Groups["Keyword"].Success)
            {
                spans.Add(new Span(match.Value, kwStyle));
            }
            else
            {
                spans.Add(new Span(match.Value, defaultStyle));
            }
        }

        var lines = SplitSpansByNewline(spans);
        int currentY = area.Y;

        foreach (var lineSpans in lines)
        {
            if (currentY >= area.Bottom) break;
            InlineText.Render(buffer, area.X, currentY, area.Right, lineSpans);
            currentY++;
        }
    }

    private static List<List<Span>> SplitSpansByNewline(List<Span> spans)
    {
        var result = new List<List<Span>>();
        var currentLine = new List<Span>();

        foreach (var span in spans)
        {
            var parts = span.Text.Split('\n');
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    result.Add(currentLine);
                    currentLine = new List<Span>();
                }
                if (!string.IsNullOrEmpty(parts[i]))
                {
                    currentLine.Add(new Span(parts[i].Replace("\r", ""), span.Style));
                }
            }
        }
        
        if (currentLine.Count > 0)
        {
            result.Add(currentLine);
        }

        return result;
    }
}
