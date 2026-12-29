using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DesktopStreich.Capture
{
    /// Ein Desktop-Eintrag laut Explorer. Koordinaten relativ zur linken oberen Ecke aller Monitore.
    sealed class ShellItem : IDisposable
    {
        public string Name;
        public Rectangle IconRect;
        public Rectangle LabelArea; // Bereich, in dem der Schriftzug liegen kann
        public IntPtr ShellId;      // absolute PIDL
        public object Item;         // IShellItem
        public void Dispose() { if (Item != null) { Marshal.ReleaseComObject(Item); Item = null; } }
    }

    /// Fragt den Explorer über die offizielle IFolderView-Schnittstelle nach Icons, ohne in dessen Speicher zu greifen.
    static class ShellDesktop
    {
        public static List<ShellItem> ReadItems()
        {
            var result = new List<ShellItem>();
            var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
            object loc = 0, root = null;
            int hwnd;
            var provider = (IServiceProvider)windows.FindWindowSW(ref loc, ref root, 8 /*SWC_DESKTOP*/, out hwnd, 1 /*SWFO_NEEDDISPATCH*/);
            Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iidBrowser = typeof(IShellBrowser).GUID;
            object o;
            Marshal.ThrowExceptionForHR(provider.QueryService(ref sid, ref iidBrowser, out o));
            object viewObject;
            Marshal.ThrowExceptionForHR(((IShellBrowser)o).QueryActiveShellView(out viewObject));
            var view = (IFolderView2)viewObject;

            int count, mode, size;
            Marshal.ThrowExceptionForHR(view.ItemCount(2 /*SVGIO_ALLVIEW*/, out count));
            Marshal.ThrowExceptionForHR(view.GetViewModeAndIconSize(out mode, out size));
            Native.POINT spacing;
            Marshal.ThrowExceptionForHR(view.GetSpacing(out spacing));
            Guid iidItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");

            for (int i = 0; i < count; i++)
            {
                IntPtr pidl;
                if (view.Item(i, out pidl) != 0) continue;
                try
                {
                    Native.POINT p;
                    object item;
                    if (view.GetItemPosition(pidl, out p) != 0) continue;
                    if (view.GetItem(i, ref iidItem, out item) != 0) continue;
                    string name;
                    ((IShellItem)item).GetDisplayName(0, out name);
                    var icon = new Rectangle(p.X, p.Y, size, size);
                    IntPtr id;
                    Native.SHGetIDListFromObject(item, out id); // bleibt bis zum Programmende gültig
                    result.Add(new ShellItem
                    {
                        Name = name,
                        Item = item,
                        ShellId = id,
                        IconRect = icon,
                        LabelArea = new Rectangle(p.X + size / 2 - spacing.X / 2, icon.Bottom, spacing.X, Math.Max(16, spacing.Y - size))
                    });
                }
                finally { Marshal.FreeCoTaskMem(pidl); }
            }
            return result;
        }
    }

    #region COM-Schnittstellen (nur benutzte Methoden mit echter Signatur, _x = Platzhalter für die Reihenfolge)

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8();
        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([In] ref object loc, [In] ref object root, int cls, out int hwnd, int options);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView2
    {
        void _1(); void _2(); void _3();
        [PreserveSig] int Item(int index, out IntPtr pidl);
        [PreserveSig] int ItemCount(uint flags, out int count);
        void _6(); void _7(); void _8();
        [PreserveSig] int GetItemPosition(IntPtr pidl, out Native.POINT p);
        [PreserveSig] int GetSpacing(out Native.POINT p);
        void _11(); void _12();
        [PreserveSig] int SelectItem(int index, uint flags);
        void _14();
        // ab hier IFolderView2
        void _15(); void _16(); void _17(); void _18(); void _19(); void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26();
        [PreserveSig] int GetItem(int index, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object item);
        void _28(); void _29(); void _30(); void _31(); void _32(); void _33();
        [PreserveSig] int GetViewModeAndIconSize(out int mode, out int size);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void _1(); void _2();
        void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(Size size, int flags, out IntPtr bitmap);
    }

    #endregion
}
