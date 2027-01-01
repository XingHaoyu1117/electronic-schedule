using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ElectronicSchedule;

/// <summary>单行横向课程带：课程名称优先，时间作为较小的辅助信息。</summary>
public sealed class LessonList : Panel
{
    private readonly Font font;
    private readonly Font fontActive;
    private readonly Font timeFont;
    private readonly Color rowBack;
    private readonly Color rowBackActive;
    private readonly Color textColor;
    private readonly Color textActive;
    private readonly List<Panel> rows = new();
    private readonly List<Label> titles = new();
    private readonly List<Label> times = new();
    private readonly List<int> preferredWidths = new();
    private readonly List<int> baseLefts = new();
    private int scrollOffset;

    private int rowHeight = 50;
    private int gap = 5;
    private int lastAutoScrolledIndex = -1;

    public LessonList(Font font, Font fontActive, Color rowBack, Color rowBackActive,
        Color textColor, Color textActive)
    {
        this.font = font;
        this.fontActive = fontActive;
        timeFont = new Font(font.FontFamily, Math.Max(8f, font.Size * 0.78f), FontStyle.Regular);
        this.rowBack = rowBack;
        this.rowBackActive = rowBackActive;
        this.textColor = textColor;
        this.textActive = textActive;

        // Manual child positioning avoids native scrollbars on both Windows 7 and 10.
        AutoScroll = false;
        BackColor = Color.Transparent;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        TabStop = false;
    }

    public void Configure(int rowHeightPx, int spacing)
    {
        rowHeight = rowHeightPx;
        gap = spacing;
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Height = rowHeight;
            rows[i].Margin = new Padding(0, 0, gap, 0);
            LayoutRow(i);
        }
    }

    public int RowsHeight(int rowCount) => rowHeight;

    public void Build(IReadOnlyList<Lesson> lessons, int totalWidth)
    {
        SuspendLayout();
        foreach (var row in rows)
            row.Dispose();
        rows.Clear();
        titles.Clear();
        times.Clear();
        preferredWidths.Clear();
        baseLefts.Clear();
        scrollOffset = 0;
        Controls.Clear();

        if (lessons.Count == 0)
        {
            AddRow("今天没有安排课程", "—", Math.Max(150, totalWidth));
        }
        else
        {
            foreach (var lesson in lessons)
            {
                string marker = !string.IsNullOrWhiteSpace(lesson.Date) ? " · 调课" : string.Empty;
                string subtitle = $"{lesson.Start}–{lesson.End}{marker}";
                AddRow(lesson.Name, subtitle, MeasurePreferredWidth(lesson.Name, subtitle));
            }
        }

        SetRowWidth(totalWidth);
        ResumeLayout();
    }

    private void AddRow(string title, string subtitle, int preferredWidth)
    {
        var row = new Panel
        {
            Height = rowHeight,
            Margin = new Padding(0, 0, gap, 0),
            BackColor = rowBack
        };
        var titleLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = Math.Max(1, rowHeight * 3 / 5),
            Padding = new Padding(3, 1, 3, 0),
            AutoEllipsis = true,
            Font = font,
            ForeColor = textColor,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.BottomCenter,
            UseMnemonic = false,
            Text = title
        };
        var timeLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(2, 0, 2, 2),
            AutoEllipsis = true,
            Font = timeFont,
            ForeColor = Color.FromArgb(190, 198, 208),
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.TopCenter,
            UseMnemonic = false,
            Text = subtitle
        };
        row.Controls.Add(timeLabel);
        row.Controls.Add(titleLabel);
        rows.Add(row);
        titles.Add(titleLabel);
        times.Add(timeLabel);
        preferredWidths.Add(preferredWidth);
        Controls.Add(row);
    }

    private void LayoutRow(int index)
    {
        if (index < 0 || index >= rows.Count) return;
        titles[index].Height = Math.Max(1, rowHeight * 3 / 5);
    }

    public void SetRowWidth(int totalWidth)
    {
        if (rows.Count == 0) return;

        scrollOffset = 0;
        baseLefts.Clear();
        int spacingTotal = gap * Math.Max(0, rows.Count - 1);
        int availableWidth = Math.Max(0, totalWidth - spacingTotal);
        int preferredTotal = 0;
        foreach (int width in preferredWidths) preferredTotal += width;

        bool canFit = preferredTotal <= availableWidth;
        int assignedWidth = 0;
        int left = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            int itemWidth = preferredWidths[i];
            if (canFit && preferredTotal > 0)
            {
                itemWidth = i == rows.Count - 1
                    ? availableWidth - assignedWidth
                    : (int)Math.Round((double)preferredWidths[i] * availableWidth / preferredTotal);
                assignedWidth += itemWidth;
            }

            itemWidth = Math.Max(112, itemWidth);
            baseLefts.Add(left);
            rows[i].Bounds = new Rectangle(left, 0, itemWidth, rowHeight);
            rows[i].Margin = Padding.Empty;
            left += itemWidth + gap;
        }
        ApplyHorizontalOffset();
    }

    private void ApplyHorizontalOffset()
    {
        for (int i = 0; i < rows.Count; i++)
            rows[i].Left = baseLefts[i] - scrollOffset;
    }

    private int MeasurePreferredWidth(string title, string subtitle)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        int titleWidth = Math.Max(
            TextRenderer.MeasureText(title, font, Size.Empty, flags).Width,
            TextRenderer.MeasureText(title, fontActive, Size.Empty, flags).Width);
        int subtitleWidth = TextRenderer.MeasureText(subtitle, timeFont, Size.Empty, flags).Width;
        return Math.Max(112, Math.Max(titleWidth, subtitleWidth) + 20);
    }

    public void SetStatus(IReadOnlyList<Lesson> lessons, DateTime now, int active, int next)
    {
        for (int i = 0; i < rows.Count && i < lessons.Count; i++)
        {
            if (i == active)
            {
                titles[i].Font = fontActive;
                titles[i].ForeColor = textActive;
                rows[i].BackColor = rowBackActive;
            }
            else if (i == next)
            {
                titles[i].Font = fontActive;
                titles[i].ForeColor = Color.FromArgb(220, 232, 244);
                rows[i].BackColor = Color.FromArgb(48, 58, 70);
            }
            else if (lessons[i].EndTime <= now.TimeOfDay)
            {
                titles[i].Font = font;
                titles[i].ForeColor = Color.FromArgb(128, 136, 146);
                rows[i].BackColor = rowBack;
            }
            else
            {
                titles[i].Font = font;
                titles[i].ForeColor = textColor;
                rows[i].BackColor = rowBack;
            }
        }

        int anchorIndex = active >= 0 && active < rows.Count
            ? active
            : next >= 0 && next < rows.Count ? next : -1;

        if (anchorIndex >= 0 && anchorIndex != lastAutoScrolledIndex)
        {
            int contentWidth = rows.Count > 0
                ? baseLefts[rows.Count - 1] + rows[rows.Count - 1].Width
                : 0;

            if (contentWidth <= ClientSize.Width)
                scrollOffset = 0;
            else
                scrollOffset = Math.Max(0, Math.Min(baseLefts[anchorIndex],
                    contentWidth - ClientSize.Width));

            ApplyHorizontalOffset();
            lastAutoScrolledIndex = anchorIndex;
        }
    }
}