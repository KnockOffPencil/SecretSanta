namespace SecretSanta.Desktop;

internal sealed class ParticipantGrid : DataGridView
{
    internal event EventHandler<DataGridViewCellMouseEventArgs>? HeaderMouseClick;
    private int? _headerMouseDownColumn;

    protected override void WndProc(ref Message message)
    {
        const int leftButtonDown = 0x0201;
        const int leftButtonUp = 0x0202;
        var position = unchecked((int)(long)message.LParam);
        var x = (short)(position & 0xffff);
        var y = (short)(position >> 16);
        var hit = HitTest(x, y);
        if (message.Msg == leftButtonDown
            && hit.Type == DataGridViewHitTestType.ColumnHeader
            && !IsColumnDivider(x, hit.ColumnIndex))
        {
            _headerMouseDownColumn = hit.ColumnIndex;
            return;
        }

        if (message.Msg != leftButtonUp || _headerMouseDownColumn == null)
        {
            base.WndProc(ref message);
            return;
        }

        var column = _headerMouseDownColumn.Value;
        _headerMouseDownColumn = null;
        if (hit.Type == DataGridViewHitTestType.ColumnHeader && hit.ColumnIndex == column)
        {
            HeaderMouseClick?.Invoke(this, new DataGridViewCellMouseEventArgs(
                column, -1, x, y, new MouseEventArgs(MouseButtons.Left, 1, x, y, 0)));
        }
    }

    private bool IsColumnDivider(int x, int columnIndex)
    {
        if (columnIndex < 0) return false;
        var column = Columns[columnIndex];
        var left = column.HeaderCell.ColumnIndex == 0
            ? RowHeadersVisible ? RowHeadersWidth : 0
            : GetColumnDisplayRectangle(columnIndex, true).Left;
        var right = GetColumnDisplayRectangle(columnIndex, true).Right;
        const int resizeWidth = 3;
        return x <= left + resizeWidth || x >= right - resizeWidth;
    }
}
