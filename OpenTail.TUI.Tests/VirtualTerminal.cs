namespace OpenTail.TUI.Tests;

// A terminal for tests. It applies the bytes the renderer writes to a grid of cells, the way a terminal would, so a test
// can check what a user would see rather than the text of the escape codes. It implements the sequences the renderer
// and the driver write, and nothing more.
//
// Glyph widths follow the rule the renderer relies on: a cluster takes the columns of its base character, two columns
// after U+FE0F on a one-column base, and two columns for a regional-indicator pair. A joined sequence stays one glyph.
// This checks that the renderer and the terminal model agree. It is not a test of a real terminal.
internal sealed class VirtualTerminal
{
    private const char Esc = '\u001b';
    private const char ZeroWidthJoiner = '‍';
    private const char VariationSelector16 = '️';

    private static readonly int[] CubeLevels = { 0, 95, 135, 175, 215, 255 };

    private readonly int _width;
    private readonly int _height;
    private readonly Cell[] _cells;
    private int _row;
    private int _column;
    private bool _pendingWrap;
    private Style _style = Style.Default;

    // The glyph that the next zero-width runes attach to, and whether a joiner has just been seen.
    private int _glyphRow = -1;
    private int _glyphColumn = -1;
    private int _glyphWidth;
    private bool _joinNext;
    private bool _regionalOpen;

    public VirtualTerminal(int width, int height)
    {
        _width = width;
        _height = height;
        _cells = new Cell[width * height];
        Array.Fill(_cells, Cell.Empty);
    }

    public int Row => _row;

    public int Column => _column;

    /// <summary>The body of each operating-system command (OSC) received, without its introducer or terminator.</summary>
    public List<string> OscSequences { get; } = new();

    /// <summary>A snapshot of the screen as a buffer, so it can be compared with a frame cell by cell.</summary>
    public CellBuffer Screen()
    {
        var buffer = new CellBuffer(_width, _height);
        for (var y = 0; y < _height; y++)
            for (var x = 0; x < _width; x++)
                buffer[x, y] = _cells[(y * _width) + x];

        return buffer;
    }

    public void Write(string text)
    {
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index];
            if (c == Esc)
            {
                index = ParseEscape(text, index);
                continue;
            }

            if (c == '\r')
            {
                _column = 0;
                _pendingWrap = false;
                index++;
                continue;
            }

            if (c == '\n')
            {
                LineFeed();
                index++;
                continue;
            }

            if (c == '\b')
            {
                if (_column > 0)
                    _column--;
                _pendingWrap = false;
                index++;
                continue;
            }

            // Other control characters are not drawn.
            if (c < ' ' || c == '\u007f')
            {
                index++;
                continue;
            }

            _ = Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out var consumed);
            Put(rune);
            index += Math.Max(1, consumed);
        }
    }

    private void Put(Rune rune)
    {
        var width = TextWidth.RuneWidth(rune);

        // Combining marks, joiners and selectors take no column, and neither does a glyph that follows a joiner.
        if (width == 0 || _joinNext)
        {
            Attach(rune);
            return;
        }

        // The second regional indicator of a flag joins the first, and the pair takes two columns.
        if (IsRegional(rune) && _regionalOpen && !_pendingWrap && _glyphRow == _row && _column == _glyphColumn + 1)
        {
            Attach(rune);
            PlaceContinuation();
            _regionalOpen = false;
            return;
        }

        if (_pendingWrap || _column + width > _width)
            WrapNow();

        var index = (_row * _width) + _column;
        _cells[index] = new Cell(rune, _style);
        if (width == 2 && _column + 1 < _width)
            _cells[index + 1] = new Cell(TextWidth.WideContinuation, _style);

        _glyphRow = _row;
        _glyphColumn = _column;
        _glyphWidth = width;
        _regionalOpen = IsRegional(rune);
        _joinNext = false;
        AdvanceBy(width);
    }

    private void Attach(Rune rune)
    {
        _joinNext = rune.Value == ZeroWidthJoiner;
        if (_glyphRow < 0)
            return;

        var index = (_glyphRow * _width) + _glyphColumn;
        var cell = _cells[index];
        _cells[index] = cell with { Marks = (cell.Marks ?? string.Empty) + rune.ToString() };

        // U+FE0F asks for emoji presentation, so a one-column base takes a second column.
        if (rune.Value == VariationSelector16 && _glyphWidth == 1 && !_pendingWrap &&
            _row == _glyphRow && _column == _glyphColumn + 1)
            PlaceContinuation();
    }

    private void PlaceContinuation()
    {
        if (_column < _width)
            _cells[(_row * _width) + _column] = new Cell(TextWidth.WideContinuation, _style);

        _glyphWidth = 2;
        AdvanceBy(1);
    }

    private void AdvanceBy(int columns)
    {
        _column += columns;
        if (_column >= _width)
        {
            // The cursor stays on the last column with a wrap pending, as xterm does.
            _column = _width - 1;
            _pendingWrap = true;
        }
    }

    private void WrapNow()
    {
        _column = 0;
        _pendingWrap = false;
        NextRow();
    }

    private void LineFeed()
    {
        _column = 0;
        _pendingWrap = false;
        NextRow();
    }

    private void NextRow()
    {
        _glyphRow = -1;
        _regionalOpen = false;
        if (_row < _height - 1)
        {
            _row++;
            return;
        }

        // At the bottom the screen scrolls up one row, and the new bottom row is blank.
        Array.Copy(_cells, _width, _cells, 0, _width * (_height - 1));
        for (var x = 0; x < _width; x++)
            _cells[((_height - 1) * _width) + x] = new Cell(new Rune(' '), _style);
    }

    private int ParseEscape(string text, int index)
    {
        if (index + 1 >= text.Length)
            return text.Length;

        return text[index + 1] switch
        {
            '[' => ParseCsi(text, index + 2),
            ']' => ParseOsc(text, index + 2),
            _ => index + 2,
        };
    }

    private int ParseCsi(string text, int start)
    {
        // Parameters and intermediates come before the final byte, which is in the range @ to ~.
        var end = start;
        while (end < text.Length && (text[end] < '@' || text[end] > '~'))
            end++;

        if (end >= text.Length)
            return text.Length;

        var body = text[start..end];
        var isPrivate = body.StartsWith('?');
        Csi(text[end], isPrivate ? body[1..] : body, isPrivate);
        return end + 1;
    }

    private int ParseOsc(string text, int start)
    {
        for (var end = start; end < text.Length; end++)
        {
            if (text[end] == '\u0007')
            {
                OscSequences.Add(text[start..end]);
                return end + 1;
            }

            if (text[end] == Esc && end + 1 < text.Length && text[end + 1] == '\\')
            {
                OscSequences.Add(text[start..end]);
                return end + 2;
            }
        }

        return text.Length;
    }

    private void Csi(char final, string parameters, bool isPrivate)
    {
        var values = parameters.Length == 0
            ? Array.Empty<int>()
            : parameters.Split(';').Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();

        // A missing or zero parameter takes the default.
        int Param(int i, int fallback) => i < values.Length && values[i] != 0 ? values[i] : fallback;

        switch (final)
        {
            case 'H':
                _row = Math.Clamp(Param(0, 1) - 1, 0, _height - 1);
                _column = Math.Clamp(Param(1, 1) - 1, 0, _width - 1);
                MovedCursor();
                break;

            case 'A':
                _row = Math.Max(0, _row - Param(0, 1));
                MovedCursor();
                break;

            case 'B':
                _row = Math.Min(_height - 1, _row + Param(0, 1));
                MovedCursor();
                break;

            case 'C':
                _column = Math.Min(_width - 1, _column + Param(0, 1));
                MovedCursor();
                break;

            case 'D':
                _column = Math.Max(0, _column - Param(0, 1));
                MovedCursor();
                break;

            case 'G':
                _column = Math.Clamp(Param(0, 1) - 1, 0, _width - 1);
                MovedCursor();
                break;

            case 'K':
                EraseLine(values.Length > 0 ? values[0] : 0);
                break;

            case 'J':
                EraseScreen(values.Length > 0 ? values[0] : 0);
                break;

            case 'm':
                Sgr(parameters);
                break;

            // Private modes (cursor visibility, alternate screen, bracketed paste) do not change what is drawn here.
            case 'h' or 'l' when isPrivate:
                break;
        }
    }

    private void MovedCursor()
    {
        _pendingWrap = false;
        _glyphRow = -1;
        _regionalOpen = false;
    }

    private void EraseLine(int mode)
    {
        var rowStart = _row * _width;
        var (from, to) = mode switch
        {
            1 => (rowStart, rowStart + _column + 1),
            2 => (rowStart, rowStart + _width),
            _ => (rowStart + _column, rowStart + _width),
        };
        Erase(from, to);
        MovedCursor();
    }

    private void EraseScreen(int mode)
    {
        var cursor = (_row * _width) + _column;
        var (from, to) = mode switch
        {
            1 => (0, cursor + 1),
            2 or 3 => (0, _width * _height),
            _ => (cursor, _width * _height),
        };
        Erase(from, to);
        MovedCursor();
    }

    private void Erase(int from, int to)
    {
        for (var i = from; i < to; i++)
            _cells[i] = new Cell(new Rune(' '), _style);
    }

    private void Sgr(string parameters)
    {
        var parts = parameters.Length == 0 ? new[] { "0" } : parameters.Split(';');
        for (var i = 0; i < parts.Length; i++)
        {
            var code = int.TryParse(parts[i], out var n) ? n : 0;
            switch (code)
            {
                case 0: _style = Style.Default; break;
                case 1: _style = _style.WithBold(); break;
                case 2: _style = _style.WithDim(); break;
                case 4: _style = _style.WithUnderline(); break;
                case 7: _style = _style.WithReverse(); break;
                case 22: _style = _style with { Bold = false, Dim = false }; break;
                case 24: _style = _style.WithUnderline(false); break;
                case 27: _style = _style.WithReverse(false); break;
                case 39: _style = _style with { Foreground = null }; break;
                case 49: _style = _style with { Background = null }; break;
                case 38 or 48:
                    var color = ReadColor(parts, ref i);
                    _style = code == 38 ? _style.WithForeground(color) : _style.WithBackground(color);
                    break;
            }
        }
    }

    private static Color ReadColor(string[] parts, ref int i)
    {
        if (i + 1 < parts.Length && parts[i + 1] == "5" && i + 2 < parts.Length)
        {
            var index = int.Parse(parts[i + 2]);
            i += 2;
            return PaletteColor(index);
        }

        if (i + 1 < parts.Length && parts[i + 1] == "2" && i + 4 < parts.Length)
        {
            var color = new Color(byte.Parse(parts[i + 2]), byte.Parse(parts[i + 3]), byte.Parse(parts[i + 4]));
            i += 4;
            return color;
        }

        return Color.Black;
    }

    private static Color PaletteColor(int index)
    {
        if (index >= 232)
        {
            var gray = (byte)(8 + (10 * (index - 232)));
            return new Color(gray, gray, gray);
        }

        var cube = index - 16;
        return new Color(
            (byte)CubeLevels[cube / 36],
            (byte)CubeLevels[(cube / 6) % 6],
            (byte)CubeLevels[cube % 6]);
    }

    private static bool IsRegional(Rune rune) => rune.Value is >= 0x1F1E6 and <= 0x1F1FF;
}
