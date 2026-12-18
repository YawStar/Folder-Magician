using System.Reflection;

namespace YawStar.FolderMagician;

/// <summary>
/// The original .ico files, embedded in the exe (RESOURCES\ICONS in the AutoIt build):
/// Main_Icon (magician hat), Custom / Color / Design / Personal mode icons.
/// </summary>
internal static class AppIcons
{
    private static readonly Dictionary<string, Icon> Cache = new();

    public static Icon Main => Load("Main_Icon");
    public static Icon Custom => Load("Custom_Icon");
    public static Icon Color => Load("Color_Icon");
    public static Icon Design => Load("Design_Icon");
    public static Icon Personal => Load("Personal_Icon");

    public static Icon ModeIcon(int mode) => mode switch
    {
        0 => Custom,
        1 => Color,
        2 => Design,
        _ => Personal,
    };

    /// <summary>Bitmap of an embedded icon at the requested size. Caller owns it.</summary>
    public static Bitmap Bitmap(Icon icon, int size)
    {
        using var sized = new Icon(icon, size, size);
        return sized.ToBitmap();
    }

    private static Icon Load(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var cached)) return cached;

            Icon icon;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using Stream? stream = asm.GetManifestResourceStream($"YawStar.FolderMagician.{name}.ico");
                icon = stream != null ? new Icon(stream) : IconFactory.CreateAppIcon();
            }
            catch
            {
                icon = IconFactory.CreateAppIcon();
            }

            Cache[name] = icon;
            return icon;
        }
    }
}
