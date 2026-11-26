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
        DefaultStyle<float> sharedFontSize = 18;
        for (int i = 0; i < list.Length; i++)
        {
            list[i] = new Button() { Text = i.ToString(), FontSize = sharedFontSize };
        }

        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
        Console.WriteLine($"{list.Length} instances: {allocatedBytes:N0} bytes ({allocatedBytes / 1024.0:N2} KB)");
        //1000 instances: 1,279,208 bytes (1,249.23 KB)
        //Style实现后:
        //默认Style
        //1000 instances: 983,208 bytes (960.16 KB)
        //每实例LocalStyle
        //1000 instances: 1,391,752 bytes (1,359.13 KB)
        //每实例LocalStyle，修改Style.私有样式字段为非Nullable后
        //1000 instances: 1,359,568 bytes (1,327.70 KB)

        //最新实现:
        //1.默认Style
        //1000 instances: 993,240 bytes (969.96 KB)
        //2.每实例LocalStyle FontSize=18
        //1000 instances: 1,289,296 bytes (1,259.08 KB)
        //3.每实例共享 sharedFontSize = 18
        //1000 instances: 1,081,328 bytes (1,055.98 KB)

        //Button和TextBase的Width & Height改为StyleProperty
        //1.默认Style
        //1000 instances: 928,896 bytes (907.12 KB)
        //2.每实例LocalStyle FontSize=18
        //1000 instances: 1,104,952 bytes (1,079.05 KB)
        //3.每实例共享 sharedFontSize = 18
        //1000 instances: 1,016,984 bytes (993.15 KB)
    }
}