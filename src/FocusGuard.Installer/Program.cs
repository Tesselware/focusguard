using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

namespace Tesselware.FocusGuard.Installer;

internal static class Program
{
    private const string PayloadResource = "Tesselware.FocusGuard.Installer.Assets.payload.zip";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var targetDirectory = Environment.GetEnvironmentVariable("FOCUSGUARD_INSTALL_DIRECTORY")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Tesselware",
                "FocusGuard");
        var silent = string.Equals(Environment.GetEnvironmentVariable("FOCUSGUARD_INSTALLER_NO_UI"), "1", StringComparison.Ordinal);
        var skipLaunch = string.Equals(Environment.GetEnvironmentVariable("FOCUSGUARD_INSTALLER_NO_LAUNCH"), "1", StringComparison.Ordinal);

        try
        {
            InstallPayload(targetDirectory);
            var executable = Path.Combine(targetDirectory, "Tesselware.FocusGuard.exe");
            if (!silent)
            {
                MessageBox.Show(
                    $"FocusGuard установлен в:\n{targetDirectory}",
                    "Tesselware FocusGuard 0.2.0",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            if (!skipLaunch && File.Exists(executable))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = executable,
                    UseShellExecute = true,
                    WorkingDirectory = targetDirectory
                });
            }
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Установку не удалось завершить.\n\n{exception.Message}",
                "Tesselware FocusGuard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static void InstallPayload(string targetDirectory)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var resource = assembly.GetManifestResourceStream(PayloadResource)
            ?? throw new InvalidOperationException("В установщике отсутствует payload приложения.");
        using var archive = new ZipArchive(resource, ZipArchiveMode.Read);
        Directory.CreateDirectory(targetDirectory);

        foreach (var entry in archive.Entries)
        {
            var destinationPath = Path.GetFullPath(Path.Combine(targetDirectory, entry.FullName));
            var root = Path.GetFullPath(targetDirectory + Path.DirectorySeparatorChar);
            if (!destinationPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Путь внутри payload выходит за каталог установки.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }
}
