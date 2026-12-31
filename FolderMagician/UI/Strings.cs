namespace YawStar.FolderMagician;
internal static class Strings
{
    public static bool Burmese { get; set; }
    public static string T(string en, string my) => Burmese ? my : en;
}
