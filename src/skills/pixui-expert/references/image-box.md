# ImageBox

`ImageBox` renders an `ImageSource`.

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
