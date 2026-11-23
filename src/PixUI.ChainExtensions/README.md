链式调用的扩展方法

```csharp
public class Demo : View
{
    public Demo()
    {
        Child = new Text()
                    .WithWidth(100)
                    .WithFontSize(18);
    }
}
```