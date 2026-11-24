using System;
using NUnit.Framework;

namespace PixUI.UnitTests;

public class StyleTest
{
    [Test]
    public void MemAllocTest()
    {
        var list = new Button[1000];
        var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < list.Length; i++)
        {
            list[i] = new Button() { Text = i.ToString(), Style = { FontSize = 18f } };
        }

        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
        Console.WriteLine(
            $"{list.Length} Button instances (including Text): {allocatedBytes:N0} bytes ({allocatedBytes / 1024.0:N2} KB)");
        //1000 Button instances (including Text): 1,279,208 bytes (1,249.23 KB)
        //Style实现后:
        //默认Style
        //1000 Button instances (including Text): 983,208 bytes (960.16 KB)
        //每实例LocalStyle
        //1000 Button instances (including Text): 1,391,752 bytes (1,359.13 KB)
        //每实例LocalStyle，修改Style.私有样式字段为非Nullable后
        //1000 Button instances (including Text): 1,359,568 bytes (1,327.70 KB)
    }
}