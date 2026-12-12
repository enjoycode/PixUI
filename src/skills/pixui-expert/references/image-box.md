# ImageBox

`ImageBox` renders an `ImageSource`.

`ImageSource` wraps image data: `FromEncodedData(bytes)` loads synchronously from bytes; `FromNetwork(url)` loads
asynchronously; get `Image` on handle `OnLoaded` after success or failure.

```csharp
var bytes = ResourceLoad.LoadBytes("Resources.Cat.webp");
var image = ImageSource.FromEncodedData(bytes);

new Card
{
    Width = 200,
    Height = 266,
    Child = new ImageBox { ImageSource = image }
};
```
