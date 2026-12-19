using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Walpicon;

internal static class UiLibrary
{
    [ModuleInitializer]
    internal static void Load()
    {
        using var resource = typeof(UiLibrary).Assembly.GetManifestResourceStream("Walpicon.Wpf.Ui.zip");
        if (resource == null) return; // Normal DLL reference in a development build.
        using var archive = new ZipArchive(resource, ZipArchiveMode.Read);
        using var file = archive.GetEntry("Wpf.Ui.dll")!.Open();
        using var library = new MemoryStream();
        file.CopyTo(library);
        library.Position = 0;
        AssemblyLoadContext.Default.LoadFromStream(library);
    }
}
