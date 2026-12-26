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
    private readonly List<int> preferredWidths = new();

    private int rowHeight = 72;
    private int gap = 8;
    private int lastAutoScrolledIndex = -1;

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
        preferredWidths.Clear();
        Controls.Clear();

        if (lessons.Count == 0)
        {
            var empty = NewRow("今天没有安排课程", "—");
            empty.Width = Math.Max(150, totalWidth);
            rows.Add(empty);
            preferredWidths.Add(Math.Max(150, totalWidth));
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
                preferredWidths.Add(MeasurePreferredWidth(lesson.Name, $"{lesson.Start}–{lesson.End}{marker}"));
                Controls.Add(row);
            }
        }

        SetRowWidth(totalWidth);
        ResumeLayout();
    }

    /// <summary>
    /// 按课程名称和时间内容分配宽度：短名称占用较少空间，长名称获得更多空间。
    /// 空间足够时按内容比例铺满；空间不足时保留自然宽度并允许横向滚动。
    /// </summary>
    public void SetRowWidth(int totalWidth)
    {
        if (rows.Count == 0)
            return;

        // 窗口尺寸/DPI 改变后，允许对当前课程重新执行一次定位。
        lastAutoScrolledIndex = -1;

        int spacingTotal = gap * Math.Max(0, rows.Count - 1);
        int availableWidth = Math.Max(0, totalWidth - spacingTotal);
        int preferredTotal = 0;

        foreach (int width in preferredWidths)
            preferredTotal += width;

        bool canFit = preferredTotal <= availableWidth;
        int assignedWidth = 0;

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

            rows[i].Width = Math.Max(112, itemWidth);
            rows[i].Margin = new Padding(0, 0, i == rows.Count - 1 ? 0 : gap, 0);
        }
    }

    private int MeasurePreferredWidth(string title, string subtitle)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        int titleWidth = Math.Max(
            TextRenderer.MeasureText(title, font, Size.Empty, flags).Width,
            TextRenderer.MeasureText(title, fontActive, Size.Empty, flags).Width);
        int subtitleWidth = TextRenderer.MeasureText(subtitle, font, Size.Empty, flags).Width;

        // 留出左右内边距，避免中文课程名或时间紧贴卡片边缘。
        return Math.Max(112, Math.Max(titleWidth, subtitleWidth) + 20);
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

        // 当前课程优先；课间没有当前课程时，以最近的下一节课为定位起点。
        // 定位点靠近视口左侧，使后续未开始课程自然地向右连续展示。
        int anchorIndex = active >= 0 && active < rows.Count
            ? active
            : next >= 0 && next < rows.Count ? next : -1;

        if (anchorIndex >= 0)
        {
            PerformLayout();

            int contentWidth = 0;
            foreach (var row in rows)
                contentWidth += row.Width + row.Margin.Horizontal;

            bool hasHorizontalOverflow = contentWidth > ClientSize.Width;
            if (!hasHorizontalOverflow)
            {
                // 全部课程能放下时归零，确保整天课表完整显示。
                if (HorizontalScroll.Value != 0)
                    AutoScrollPosition = Point.Empty;

                lastAutoScrolledIndex = anchorIndex;
            }
            else if (anchorIndex != lastAutoScrolledIndex)
            {
                // 不使用 ScrollControlIntoView 的自动居中/边缘策略：
                // 将当前/下一节课放到左侧，给后续未开始课程留出最大可视空间。
                // AutoScroll 会改变控件当前 Left；加回滚动偏移量，取得稳定的内容坐标。
                int contentLeft = rows[anchorIndex].Left - AutoScrollPosition.X;
                AutoScrollPosition = new Point(Math.Max(0, contentLeft), 0);
                lastAutoScrolledIndex = anchorIndex;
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