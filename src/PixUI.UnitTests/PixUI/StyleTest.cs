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
            list[i] = new Button() { Text = i.ToString() };
        }
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
        Console.WriteLine(
            $"Allocated memory for {list.Length} Button instances (including Text): {allocatedBytes:N0} bytes ({allocatedBytes / 1024.0:N2} KB)");
        //Allocated memory for 1000 Button instances (including Text): 1,279,208 bytes (1,249.23 KB)
    }
}