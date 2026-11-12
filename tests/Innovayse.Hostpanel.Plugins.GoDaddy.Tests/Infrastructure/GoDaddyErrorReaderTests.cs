using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure.Mapping;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>Only the status, a code of the right shape and the field paths are taken from an error answer.</summary>
public sealed class GoDaddyErrorReaderTests
{
    /// <summary>Builds an error body whose code is a run of capital letters.</summary>
    /// <param name="length">The length of the code.</param>
    /// <returns>The body.</returns>
    private static string CodeBody(int length)
    {
        return "{\"code\":\"" + new string('A', length) + "\"}";
    }

    /// <summary>The code and the paths of an error are read, and the message is not.</summary>
    [Fact]
    public void Read_ErrorBody_TakesTheCodeAndThePathsOnly()
    {
        var error = GoDaddyErrorReader.Read(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"message\":\"MESSAGE-MARKER\","
            + "\"fields\":[{\"path\":\"authCode\",\"message\":\"MESSAGE-MARKER\"}]}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, error.Status);
        Assert.Equal("INVALID_BODY", error.Code);
        Assert.Equal(new[] { "authCode" }, error.FieldPaths);
    }

    /// <summary>A code that is not shaped like one is dropped.</summary>
    /// <param name="code">The code in the body.</param>
    [Theory]
    [InlineData("unavailable_domain")]
    [InlineData("UNAVAILABLE DOMAIN")]
    [InlineData("1_STARTS_WITH_A_DIGIT")]
    [InlineData("example.com is taken")]
    [InlineData("")]
    public void Read_CodeOfAnUnexpectedShape_IsDropped(string code)
    {
        var error = GoDaddyErrorReader.Read(HttpStatusCode.BadRequest, "{\"code\":\"" + code + "\"}");

        Assert.Null(error.Code);
    }

    /// <summary>A code of 65 characters is dropped; one of 64 is kept.</summary>
    [Fact]
    public void Read_CodeLength_IsBoundedAtSixtyFour()
    {
        Assert.NotNull(GoDaddyErrorReader.Read(HttpStatusCode.BadRequest, CodeBody(64)).Code);
        Assert.Null(GoDaddyErrorReader.Read(HttpStatusCode.BadRequest, CodeBody(65)).Code);
    }

    /// <summary>A field that is the JSON null is left out, instead of failing the reading of the error.</summary>
    [Fact]
    public void Read_NullFieldElement_IsLeftOut()
    {
        var error = GoDaddyErrorReader.Read(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":[null,{\"path\":\"authCode\"},null]}");

        Assert.Equal("INVALID_BODY", error.Code);
        Assert.Equal(new[] { "authCode" }, error.FieldPaths);
    }

    /// <summary>A body that is not JSON gives an error with the status only.</summary>
    [Fact]
    public void Read_BodyThatIsNotJson_GivesTheStatusOnly()
    {
        var error = GoDaddyErrorReader.Read(HttpStatusCode.Forbidden, "<html>forbidden</html>");

        Assert.Equal(HttpStatusCode.Forbidden, error.Status);
        Assert.Null(error.Code);
        Assert.Empty(error.FieldPaths);
    }

    /// <summary>
    /// At most twenty paths are kept, and a path that is empty or longer than 200 characters is dropped.
    /// </summary>
    [Fact]
    public void Read_Paths_AreBounded()
    {
        var fields = string.Join(',', Enumerable.Range(0, 30).Select(number => "{\"path\":\"field" + number + "\"}"));
        var long200 = new string('p', 201);
        var body = "{\"fields\":[{\"path\":\"\"},{\"path\":\"" + long200 + "\"}," + fields + "]}";

        var error = GoDaddyErrorReader.Read(HttpStatusCode.BadRequest, body);

        Assert.Equal(20, error.FieldPaths.Count);
        Assert.Equal("field0", error.FieldPaths[0]);
    }
}
