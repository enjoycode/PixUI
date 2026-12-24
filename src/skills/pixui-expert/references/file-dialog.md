# FileDialog

Native open/save file dialogs, routed per platform through `UIApplication.FileDialogProvider`
(`IPlatformFileDialog`). The API lives in namespace `PixUI.Platform` and is exposed as extension methods on
`UIWindow?`; from inside a widget call them through `Window`. A null or unattached window is skipped gracefully:
open returns an empty result array, save completes immediately.

```csharp
using PixUI.Platform;

// OpenFileOptions: Title, AllowMultiple (default false), MaxFileSize (default 2 * 1024 * 1024)
var files = await Window.OpenFileAsync(new OpenFileOptions { Title = "Open File" });
foreach (var file in files)
{
    // Each result carries FileName and FileStream, the stream to read; dispose it when done
    Console.WriteLine($"{file.FileName}: {file.FileStream.Length}");
    await file.FileStream.DisposeAsync();
}
```

User cancel yields an empty result array.

```csharp
// SaveFileOptions: Title, FileName, FileStream (the stream to write)
using var stream = new MemoryStream();
await SaveTextAsync(stream);
stream.Position = 0;

await Window.SaveFileAsync(new SaveFileOptions
{
    Title = "Save File",
    FileName = "HelloWorld.txt",
    FileStream = stream
});
```

Signatures:

```csharp
Task<OpenFileResult[]> OpenFileAsync(this UIWindow? window, OpenFileOptions options);
Task SaveFileAsync(this UIWindow? window, SaveFileOptions options);
```

- `OpenFileOptions`: `Title` (string), `AllowMultiple` (bool, default `false`), `MaxFileSize` (int, default
  `2 * 1024 * 1024`).
- `OpenFileResult`: `FileName` and `FileStream` (the stream to read).
- `SaveFileOptions`: `Title`, `FileName`, and `FileStream` (the stream to write).
