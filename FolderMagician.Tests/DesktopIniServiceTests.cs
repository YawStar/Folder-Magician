using Xunit;
namespace YawStar.FolderMagician.Tests;
public class DesktopIniServiceTests
{
    [Fact]
    public void Restore_RemovesOurKeys()
    {
        string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "desktop.ini"), "[.ShellClassInfo]\r\nIconResource=test.ico,0\r\n");
            DesktopIniService.RestoreDefault(dir);
            string ini = Path.Combine(dir, "desktop.ini");
            Assert.True(!File.Exists(ini) || !File.ReadAllText(ini).Contains("IconResource"));
        }
        finally { try { new DirectoryInfo(dir).Attributes = FileAttributes.Normal; Directory.Delete(dir, true); } catch { } }
    }
}
