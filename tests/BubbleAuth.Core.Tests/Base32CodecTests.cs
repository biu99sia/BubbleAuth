using System.Text;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Tests;

public class Base32CodecTests
{
    [Theory]
    [InlineData("f", "MY======")]
    [InlineData("fo", "MZXQ====")]
    [InlineData("foo", "MZXW6===")]
    [InlineData("foob", "MZXW6YQ=")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI======")]
    public void Rfc4648Vectors(string input, string encoded)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(input);
        Assert.Equal(encoded, Base32Codec.Encode(bytes));
        Assert.Equal(bytes, Base32Codec.Decode(encoded));
        Assert.Equal(bytes, Base32Codec.Decode(encoded.TrimEnd('=')));
    }

    [Fact]
    public void IgnoresSeparatorsAndCase() =>
        Assert.Equal("foobar"u8.ToArray(), Base32Codec.Decode("mzx w6-yt\tboi\r\n"));

    [Theory]
    [InlineData("abcd0")]
    [InlineData("mЯ")]
    [InlineData("A")]
    [InlineData("===== ")]
    [InlineData(" - ")]
    [InlineData("M=Y")]
    [InlineData("MY=")]
    [InlineData("MZ")]
    public void RejectsMalformedInput(string input) => Assert.Throws<FormatException>(() => Base32Codec.Decode(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void RequiresInput(string? value) =>
        Assert.ThrowsAny<ArgumentException>(() => Base32Codec.Decode(value!));
}
