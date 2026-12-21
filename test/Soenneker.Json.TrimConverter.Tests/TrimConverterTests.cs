using AwesomeAssertions;

namespace Soenneker.Json.TrimConverter.Tests;

public class TrimConverterTests
{
    [Test]
    public void Should_convert_with_systemtextjson()
    {
        var testClass = new TestClass { Test = "  blah  " };

        string result = System.Text.Json.JsonSerializer.Serialize(testClass);
        result.Should().Be("{\"Test\":\"  blah  \"}");
    }

    [Test]
    public void Should_trim_during_deserialization()
    {
        TestClass? result = System.Text.Json.JsonSerializer.Deserialize<TestClass>("{\"Test\":\"  blah  \"}");

        result.Should().NotBeNull();
        result!.Test.Should().Be("blah");
    }

    [Test]
    public void Should_trim_ascii_and_unicode_edges_around_utf8_text()
    {
        foreach (string padding in new[] { "  ", " \u2003 ", "\u00A0" })
        {
            string json = "{\"Test\":\"" + padding + "caf\u00E9s" + padding + "\"}";
            var result = System.Text.Json.JsonSerializer.Deserialize<TestClass>(json);

            result!.Test.Should().Be("caf\u00E9s");
        }
    }

    [Test]
    public void Should_trim_long_ascii_padding_and_blank_values()
    {
        string padding = new string(' ', 1024);
        foreach (string value in new[] { "", "abc", "a b" })
        {
            string json = "{\"Test\":\"" + padding + value + padding + "\"}";
            var result = System.Text.Json.JsonSerializer.Deserialize<TestClass>(json);

            result!.Test.Should().Be(value);
        }
    }
}
