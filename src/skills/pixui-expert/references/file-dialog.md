# FileDialog

Open files asynchronously and dispose streams after use.

```csharp
using PixUI.Platform;

var files = await FileDialog.OpenFileAsync(
    new OpenFileOptions { Title = "Open File" });

foreach (var file in files)
{
    Console.WriteLine($"{file.FileName}: {file.FileStream.Length}");
    await file.FileStream.DisposeAsync();
}
```

Save a stream with `SaveFileAsync`.

```csharp
using var stream = new MemoryStream();
await SaveTextAsync(stream);
stream.Position = 0;

await FileDialog.SaveFileAsync(new SaveFileOptions
{
    FileName = "HelloWorld.txt",
    FileStream = stream
});
```
