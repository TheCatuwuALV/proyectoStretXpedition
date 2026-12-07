#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;

internal static class ArchivosDelEstudioWindows
{
    private const uint WmDropFiles = 0x0233;
    private const uint WmNcDestroy = 0x0082;
    private const uint OfnHideReadOnly = 0x00000004;
    private const uint OfnNoChangeDir = 0x00000008;
    private const uint OfnPathMustExist = 0x00000800;
    private const uint OfnFileMustExist = 0x00001000;
    private const uint OfnExplorer = 0x00080000;
    private const int LargoRuta = 32768;

    private static readonly UIntPtr IdProcedimiento = new UIntPtr(1);
    private static readonly SubclassProc ProcesarVentana = MensajeDeVentana;
    private static IntPtr ventana;
    private static (string ruta, float x, float y)? pendiente;

    internal static bool ElegirArchivo(string rutaInicial, out string ruta)
    {
        ruta = null;
        IntPtr buffer = Marshal.AllocHGlobal(LargoRuta * sizeof(char));
        IntPtr filtro = IntPtr.Zero;
        IntPtr titulo = IntPtr.Zero;
        IntPtr carpeta = IntPtr.Zero;
        try
        {
            Marshal.WriteInt16(buffer, 0);
            filtro = Marshal.StringToHGlobalUni(
                "Audio o mapa\0*.mp3;*.wav;*.ogg;mapas.json\0\0");
            titulo = Marshal.StringToHGlobalUni("Importar audio o mapa");
            carpeta = Marshal.StringToHGlobalUni(rutaInicial);
            var opciones = new OpenFileName
            {
                Size = (uint)Marshal.SizeOf<OpenFileName>(),
                Owner = GetActiveWindow(),
                Filter = filtro,
                FilterIndex = 1,
                File = buffer,
                MaxFile = LargoRuta,
                InitialDir = carpeta,
                Title = titulo,
                Flags = OfnExplorer | OfnHideReadOnly | OfnNoChangeDir | OfnPathMustExist | OfnFileMustExist
            };
            if (GetOpenFileNameW(ref opciones))
            {
                ruta = Marshal.PtrToStringUni(buffer);
                return true;
            }
            return CommDlgExtendedError() == 0;
        }
        finally
        {
            Marshal.FreeHGlobal(carpeta);
            Marshal.FreeHGlobal(titulo);
            Marshal.FreeHGlobal(filtro);
            Marshal.FreeHGlobal(buffer);
        }
    }

    internal static void ActivarArrastre()
    {
        if (ventana != IntPtr.Zero)
            return;

        IntPtr activa = GetActiveWindow();
        if (activa != IntPtr.Zero && SetWindowSubclass(activa, ProcesarVentana, IdProcedimiento, UIntPtr.Zero))
        {
            ventana = activa;
            DragAcceptFiles(ventana, true);
        }
    }

    internal static void DesactivarArrastre()
    {
        pendiente = null;
        if (ventana == IntPtr.Zero)
            return;

        DragAcceptFiles(ventana, false);
        RemoveWindowSubclass(ventana, ProcesarVentana, IdProcedimiento);
        ventana = IntPtr.Zero;
    }

    internal static (string ruta, float x, float y)? TomarArrastre()
    {
        var archivo = pendiente;
        pendiente = null;
        return archivo;
    }

    [AOT.MonoPInvokeCallback(typeof(SubclassProc))]
    private static IntPtr MensajeDeVentana(IntPtr hwnd, uint mensaje, IntPtr wParam, IntPtr lParam,
        UIntPtr id, UIntPtr datos)
    {
        if (mensaje == WmDropFiles)
        {
            RecibirArrastre(hwnd, wParam);
            return IntPtr.Zero;
        }
        if (mensaje == WmNcDestroy && hwnd == ventana)
            DesactivarArrastre();
        return DefSubclassProc(hwnd, mensaje, wParam, lParam);
    }

    private static void RecibirArrastre(IntPtr hwnd, IntPtr hDrop)
    {
        try
        {
            if (!DragQueryPoint(hDrop, out Point punto) || !GetClientRect(hwnd, out Rect cliente)
                || cliente.Right <= 0 || cliente.Bottom <= 0)
                return;

            string ruta = null;
            if (DragQueryFileW(hDrop, uint.MaxValue, null, 0) == 1)
            {
                uint largo = DragQueryFileW(hDrop, 0, null, 0);
                if (largo == 0 || largo >= LargoRuta)
                    return;
                var texto = new StringBuilder((int)largo + 1);
                if (DragQueryFileW(hDrop, 0, texto, (uint)texto.Capacity) == 0)
                    return;
                ruta = texto.ToString();
            }

            // Convierte el punto a una fracción del área cliente para tener en cuenta el DPI.
            pendiente = (ruta, (float)punto.X / cliente.Right, 1f - (float)punto.Y / cliente.Bottom);
        }
        finally
        {
            DragFinish(hDrop);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr SubclassProc(IntPtr hwnd, uint mensaje, IntPtr wParam, IntPtr lParam,
        UIntPtr id, UIntPtr datos);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public uint Size;
        public IntPtr Owner, Instance, Filter, CustomFilter;
        public uint MaxCustomFilter, FilterIndex;
        public IntPtr File;
        public uint MaxFile;
        public IntPtr FileTitle;
        public uint MaxFileTitle;
        public IntPtr InitialDir, Title;
        public uint Flags;
        public ushort FileOffset, FileExtension;
        public IntPtr DefaultExt, CustomData, Hook, TemplateName, Reserved;
        public uint ReservedValue, FlagsEx;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hwnd, SubclassProc procedimiento, UIntPtr id, UIntPtr datos);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr hwnd, SubclassProc procedimiento, UIntPtr id);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint mensaje, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll")]
    private static extern void DragAcceptFiles(IntPtr hwnd, bool aceptar);

    [DllImport("shell32.dll")]
    private static extern bool DragQueryPoint(IntPtr hDrop, out Point punto);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint DragQueryFileW(IntPtr hDrop, uint indice, StringBuilder ruta, uint capacidad);

    [DllImport("shell32.dll")]
    private static extern void DragFinish(IntPtr hDrop);

    [DllImport("comdlg32.dll", ExactSpelling = true)]
    private static extern bool GetOpenFileNameW(ref OpenFileName opciones);

    [DllImport("comdlg32.dll")]
    private static extern uint CommDlgExtendedError();
}
#endif
