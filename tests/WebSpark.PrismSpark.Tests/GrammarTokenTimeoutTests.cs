using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.PrismSpark.Tests;

[TestClass]
public sealed class GrammarTokenTimeoutTests
{
    [TestMethod]
    public void DefaultPatternsHaveBoundedMatching()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(5), new GrammarToken("x+").Pattern.MatchTimeout);
        Assert.AreEqual(TimeSpan.FromSeconds(5), new GrammarToken(new Regex("x+", RegexOptions.IgnoreCase)).Pattern.MatchTimeout);
        Assert.IsTrue(new GrammarToken(new Regex("x+", RegexOptions.IgnoreCase)).Pattern.IsMatch("XXX"));
    }

    [TestMethod]
    public void ExplicitCallerTimeoutIsPreserved()
    {
        var pattern = new Regex("x+", RegexOptions.None, TimeSpan.FromMilliseconds(50));
        Assert.AreSame(pattern, new GrammarToken(pattern).Pattern);
    }
}
