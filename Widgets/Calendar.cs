namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class Calendar(
    DateTime date,
    Style defaultStyle = default,
    Style? headerStyle = null,
    Style? currentDayStyle = null,
    Style? weekendStyle = null) : IWidget
{
    private static readonly string[] DaysOfWeek = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width < 20 || area.Height < 8) return;

        var hdrStyle = headerStyle ?? defaultStyle.WithForeground(Color.Cyan).WithBold();
        var curStyle = currentDayStyle ?? defaultStyle.WithReverse();
        var wkndStyle = weekendStyle ?? defaultStyle.WithForeground(Color.DarkGray);

        string monthHeader = date.ToString("MMMM yyyy");
        int headerX = area.X + (area.Width - monthHeader.Length) / 2;
        buffer.SetText(headerX, area.Y, monthHeader, hdrStyle, area.Width);

        int currentY = area.Y + 2;
        int colWidth = 3;
        int startX = area.X + (area.Width - (7 * colWidth)) / 2;

        for (int i = 0; i < 7; i++)
        {
            buffer.SetText(startX + (i * colWidth), currentY, DaysOfWeek[i], hdrStyle, colWidth);
        }

        currentY++;

        DateTime firstDayOfMonth = new DateTime(date.Year, date.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
        int startDayOfWeek = (int)firstDayOfMonth.DayOfWeek;

        int currentDay = 1;
        for (int row = 0; row < 6; row++)
        {
            // A month can need six week rows; rows past the area are not drawn.
            if (currentY + row >= area.Bottom)
                break;

            for (int col = 0; col < 7; col++)
            {
                if (row == 0 && col < startDayOfWeek) continue;
                if (currentDay > daysInMonth) break;

                bool isToday = currentDay == date.Day;
                bool isWeekend = col == 0 || col == 6;

                var style = isToday ? curStyle : (isWeekend ? wkndStyle : defaultStyle);
                string dayStr = currentDay.ToString().PadLeft(2);

                buffer.SetText(startX + (col * colWidth), currentY + row, dayStr, style, colWidth);

                currentDay++;
            }
            if (currentDay > daysInMonth) break;
        }
    }
}
