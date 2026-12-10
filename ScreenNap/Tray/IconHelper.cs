using System.Reflection;
using System.Runtime.InteropServices;
using ScreenNap.Native;

namespace ScreenNap.Tray;

internal static class IconHelper
{
    internal static IntPtr LoadIconFromResource(string resourceFileName, int pixelSize)
    {
        string resourceName = $"ScreenNap.Resources.{resourceFileName}";
        Assembly assembly = Assembly.GetExecutingAssembly();

        // The icons are embedded at build time, so a missing one is a defective build
        using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The executable carries no embedded icon {resourceName}.");

        byte[] icoData = new byte[stream.Length];
        stream.ReadExactly(icoData);

        return CreateIconFromIcoData(icoData, pixelSize);
    }

    // Zero when Windows cannot create the icon; the caller reads why from the last Win32 error
    private static IntPtr CreateIconFromIcoData(byte[] icoData, int pixelSize)
    {
        if (!IcoParser.TryGetImage(icoData, pixelSize, out int imageOffset, out int imageSize))
            throw new InvalidOperationException("An embedded icon holds no image.");

        IntPtr buffer = Marshal.AllocHGlobal(imageSize);
        try
        {
            Marshal.Copy(icoData, imageOffset, buffer, imageSize);

            return User32.CreateIconFromResourceEx(
                buffer, (uint)imageSize, true, WindowStyles.ICON_RESOURCE_VERSION,
                pixelSize, pixelSize, WindowStyles.LR_DEFAULTCOLOR);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
