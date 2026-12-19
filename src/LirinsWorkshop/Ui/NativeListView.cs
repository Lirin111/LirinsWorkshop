namespace LirinsWorkshop.Ui;

/// <summary>
/// A ListView that leaves accessibility to Windows' own list view support instead of the WinForms provider.
/// With the native support, NVDA and JAWS read every column of the focused row (mod, status, versions, game),
/// as in other Windows programs; with the WinForms provider NVDA read only the mod name.
/// </summary>
public sealed class NativeListView : ListView
{
    private const int WM_GETOBJECT = 0x003D;
    private const int OBJID_CLIENT = -4;
    private const int UiaRootObjectId = -25;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_GETOBJECT)
        {
            long id = (long)m.LParam;
            if ((int)id == OBJID_CLIENT || (int)id == UiaRootObjectId)
            {
                // Let the original window procedure (comctl32) answer; Windows then uses its built-in list view proxies.
                DefWndProc(ref m);
                return;
            }
        }
        base.WndProc(ref m);
    }
}
