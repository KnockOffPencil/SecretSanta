namespace SecretSanta.Desktop;

internal sealed class ParticipantGrid : DataGridView
{
    internal event EventHandler? HeaderMouseDownStarting;
    internal event EventHandler? HeaderMouseDownFinished;

    protected override void WndProc(ref Message message)
    {
        const int leftButtonDown = 0x0201;
        var position = unchecked((int)(long)message.LParam);
        var x = (short)(position & 0xffff);
        var y = (short)(position >> 16);
        if (message.Msg != leftButtonDown || HitTest(x, y).Type != DataGridViewHitTestType.ColumnHeader)
        {
            base.WndProc(ref message);
            return;
        }

        // Grid focus can select the first row before the header click event fires.
        HeaderMouseDownStarting?.Invoke(this, EventArgs.Empty);
        try
        {
            base.WndProc(ref message);
        }
        finally
        {
            HeaderMouseDownFinished?.Invoke(this, EventArgs.Empty);
        }
    }
}
