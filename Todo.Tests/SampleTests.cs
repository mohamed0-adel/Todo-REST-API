namespace Todo.Tests;
using NUnit.Framework;
public class SampleTests
{
    [Test]
    public void Addition_ReturnsCorrectResult()
    {
        int result = 2 + 3;

        Assert.That(result, Is.EqualTo(5));
    }
}
