using System;
using System.Drawing;
using System.Windows.Forms;

public sealed class TouchPanel : Form
{
    const int PointerUpdate = 0x245, PointerDown = 0x246, PointerUp = 0x247;
    const int PointerActivate = 0x24B, PointerCaptureChanged = 0x24C;
    const int MouseActivate = 0x21;
    const int Primary = 0x2000, Canceled = 0x8000;
    int contact = -1;
    internal bool ContactActive => contact != -1;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetMessageExtraInfo();
    internal static bool FromTouch(long extra) => (extra & 0xffffff80L) == 0xff515780L;
    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return cp;
        }
    }
    public int TouchCount { get; private set; }
    readonly Timer sample = new Timer { Interval = 20 };
    Point? workPosition;
    Point touchPosition;
    long checkUntil;
    public TouchPanel() {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        sample.Tick += (s,e) => CheckCursor();
    }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        CheckCursor();
        sample.Start();
    }
    protected override void Dispose(bool disposing) {
        if (disposing) sample.Dispose();
        base.Dispose(disposing);
    }

    // Keep only the latest work point in memory. Never constrain physical mouse travel.
    public Point? CursorCorrection(Point current, long now) {
        if (!Bounds.Contains(current)) {
            workPosition = current;
            return null;
        }
        if (!workPosition.HasValue || now >= checkUntil ||
            Math.Abs(current.X - touchPosition.X) > 12 ||
            Math.Abs(current.Y - touchPosition.Y) > 12) return null;
        return workPosition;
    }
    void CheckCursor() {
        var current = Cursor.Position;
        var target = CursorCorrection(current, Environment.TickCount64);
        if (target.HasValue && Cursor.Position == current &&
            Screen.FromPoint(target.Value).Bounds.Contains(target.Value))
            Cursor.Position = target.Value;
    }
    protected override bool ShowWithoutActivation => true;

    // Pointer coordinates are in desktop pixels, including the monitor offset.
    public void HandleContact(int message, int id, int flags, Point desktop)
    {
        if ((flags & Canceled) != 0 || message == PointerCaptureChanged) {
            if (id == contact) {
                contact = -1;
                checkUntil = 0;
                OnMouseCaptureChanged(EventArgs.Empty);
            }
            return;
        }
        if (message == PointerDown) {
            if ((flags & Primary) == 0) return;
            contact = id;
            TouchCount++;
        }
        if (id != contact) return;
        touchPosition = desktop;
        checkUntil = Environment.TickCount64 + 100;
        CheckCursor();
        var p = PointToClient(desktop);
        var args = new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0);
        if (message == PointerDown) OnMouseDown(args);
        else if (message == PointerUpdate) OnMouseMove(args);
        else if (message == PointerUp) {
            contact = -1;
            OnMouseUp(args);
        }
        if (!IsDisposed) CheckCursor();
    }

    protected override void WndProc(ref Message m)
    {
        // The pointer path already handled this contact. Keep real mouse input.
        if (m.Msg is >= 0x200 and <= 0x209 && FromTouch(GetMessageExtraInfo().ToInt64())) {
            m.Result = IntPtr.Zero;
            return;
        }
        switch (m.Msg) {
            case PointerActivate:
            case MouseActivate:
                m.Result = (IntPtr)3; // Do not activate the preview.
                return;
            case PointerDown:
            case PointerUpdate:
            case PointerUp:
            case PointerCaptureChanged:
                int wp = unchecked((int)m.WParam.ToInt64());
                int lp = unchecked((int)m.LParam.ToInt64());
                HandleContact(m.Msg, wp & 0xffff, (wp >> 16) & 0xffff,
                    new Point((short)lp, (short)(lp >> 16)));
                return; // Avoid promotion to a second mouse input sequence.
        }
        base.WndProc(ref m);
    }
}
