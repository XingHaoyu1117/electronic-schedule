using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ElectronicSchedule;

/// <summary>单行横向课程带：每节课一张紧凑卡片，不再纵向堆叠。</summary>
public sealed class LessonList : FlowLayoutPanel
{
    private readonly Font font;
    private readonly Font fontActive;
    private readonly Color rowBack;
    private readonly Color rowBackActive;
    private readonly Color textColor;
    private readonly Color textActive;
    private readonly List<Label> rows = new();

    private int rowHeight = 72;
    private int gap = 8;

    public LessonList(Font font, Font fontActive, Color rowBack, Color rowBackActive,
        Color textColor, Color textActive)
    {
        this.font = font;
        this.fontActive = fontActive;
        this.rowBack = rowBack;
        this.rowBackActive = rowBackActive;
        this.textColor = textColor;
        this.textActive = textActive;

        FlowDirection = FlowDirection.LeftToRight;
        WrapContents = false;
        AutoScroll = true;
        BackColor = Color.Transparent;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        TabStop = false;
    }

    public void Configure(int rowHeightPx, int spacing)
    {
        rowHeight = rowHeightPx;
        gap = spacing;
        foreach (var row in rows)
        {
            row.Height = rowHeight;
            row.Margin = new Padding(0, 0, gap, 0);
        }
    }

    public int RowsHeight(int rowCount) => rowHeight;

    public void Build(IReadOnlyList<Lesson> lessons, int totalWidth)
    {
        SuspendLayout();
        foreach (var row in rows)
            row.Dispose();
        rows.Clear();
        Controls.Clear();

        if (lessons.Count == 0)
        {
            var empty = NewRow("今天没有安排课程", "—");
            empty.Width = Math.Max(150, totalWidth);
            rows.Add(empty);
            Controls.Add(empty);
        }
        else
        {
            for (int i = 0; i < lessons.Count; i++)
            {
                var lesson = lessons[i];
                string marker = !string.IsNullOrWhiteSpace(lesson.Date) ? " · 调课" : string.Empty;
                var row = NewRow(lesson.Name, $"{lesson.Start}–{lesson.End}{marker}");
                row.Tag = i;
                rows.Add(row);
                Controls.Add(row);
            }
        }

        SetRowWidth(totalWidth);
        ResumeLayout();
    }

    /// <summary>将可用宽度平均分给当天课程，保持单行且尽量让所有课程同时可见。</summary>
    public void SetRowWidth(int totalWidth)
    {
        if (rows.Count == 0)
            return;

        int spacingTotal = gap * Math.Max(0, rows.Count - 1);
        int itemWidth = Math.Max(112, (totalWidth - spacingTotal) / rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Width = itemWidth;
            rows[i].Margin = new Padding(0, 0, i == rows.Count - 1 ? 0 : gap, 0);
        }
    }

    public void SetStatus(IReadOnlyList<Lesson> lessons, DateTime now, int active, int next)
    {
        for (int i = 0; i < rows.Count && i < lessons.Count; i++)
        {
            var row = rows[i];
            if (i == active)
            {
                row.Font = fontActive;
                row.ForeColor = textActive;
                row.BackColor = rowBackActive;
            }
            else if (i == next)
            {
                row.Font = fontActive;
                row.ForeColor = Color.FromArgb(220, 232, 244);
                row.BackColor = Color.FromArgb(48, 58, 70);
            }
            else if (lessons[i].EndTime <= now.TimeOfDay)
            {
                row.Font = font;
                row.ForeColor = Color.FromArgb(128, 136, 146);
                row.BackColor = rowBack;
            }
            else
            {
                row.Font = font;
                row.ForeColor = textColor;
                row.BackColor = rowBack;
            }
        }
    }

    private Label NewRow(string title, string subtitle) => new()
    {
        AutoSize = false,
        Height = rowHeight,
        Margin = new Padding(0, 0, gap, 0),
        Padding = new Padding(5, 5, 5, 5),
        AutoEllipsis = true,
        Font = font,
        ForeColor = textColor,
        BackColor = rowBack,
        TextAlign = ContentAlignment.MiddleCenter,
        UseMnemonic = false,
        Text = $"{title}\n{subtitle}"
    };
}