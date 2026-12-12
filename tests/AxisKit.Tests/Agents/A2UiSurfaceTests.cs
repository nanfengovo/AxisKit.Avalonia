using System.Text.Json;
using AxisKit.Core.Agents;

namespace AxisKit.Tests.Agents;

public sealed class A2UiSurfaceTests
{
    internal const string Create = """
        {"version":"1.0","createSurface":{
          "surfaceId":"demo","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
          "components":[{"id":"root","component":"Text","text":{"@path":"/state"}}],
          "dataModel":{"state":"Ready"}
        }}
        """;
    internal const string Delete = """{"version":"1.0","deleteSurface":{"surfaceId":"demo"}}""";
    internal const string Update = """{"version":"1.0","updateDataModel":{"surfaceId":"demo","path":"/state","value":"Done"}}""";

    internal static string Components(string list) =>
        """{"version":"1.0","updateComponents":{"surfaceId":"demo","components":[""" + list + "]}}";

    [Fact]
    public void BindsReplacesClearsAndDeletesSurface()
    {
        var surface = new A2UiSurface();
        Assert.Throws<JsonException>(() => surface.Apply(Update));
        surface.Apply(Create);
        var first = Assert.IsType<A2UiNode.Text>(surface.Root);
        surface.Apply(Update);
        Assert.Equal("Ready", first.Value);
        Assert.Equal("Done", Assert.IsType<A2UiNode.Text>(surface.Root).Value);
        surface.Apply("""{"version":"1.0","updateDataModel":{"surfaceId":"demo","path":"/state","value":null}}""");
        Assert.IsType<A2UiNode.Pending>(surface.Root);
        surface.Apply("""{"version":"1.0","updateDataModel":{"surfaceId":"demo","value":{"state":"New"}}}""");
        Assert.Equal("New", Assert.IsType<A2UiNode.Text>(surface.Root).Value);
        surface.Apply(Delete);
        Assert.Null(surface.Root);
        Assert.Null(surface.SurfaceId);
        Assert.Throws<JsonException>(() => surface.Apply(Update));
        Assert.Throws<JsonException>(() => surface.Apply(Create));
    }

    [Fact]
    public void ResolvesChildrenAcrossProgressiveUpdates()
    {
        var surface = new A2UiSurface();
        surface.Apply(Create);
        surface.Apply(Components("""{"id":"root","component":"Card","child":"body"}"""));
        Assert.IsType<A2UiNode.Pending>(Assert.IsType<A2UiNode.Card>(surface.Root).Child);
        surface.Apply(Components("""
            {"id":"body","component":"Column","children":["line","summary"]},
            {"id":"line","component":"Divider"},
            {"id":"summary","component":"Text","text":"<b>plain</b>","variant":"caption"}
            """));
        var children = Assert.IsType<A2UiNode.Column>(Assert.IsType<A2UiNode.Card>(surface.Root).Child).Children;
        Assert.IsType<A2UiNode.Divider>(children[0]);
        Assert.Equal(new A2UiNode.Text("summary", "<b>plain</b>", true), children[1]);
    }

    [Fact]
    public void RejectsOverlongGraphsAndPayloads()
    {
        var surface = new A2UiSurface();
        surface.Apply(Create);
        var deep = Enumerable.Range(0, 16).Select(i =>
            JsonSerializer.Serialize(new { id = "c" + i, component = "Card", child = "c" + (i + 1) }));
        Assert.Throws<JsonException>(() => surface.Apply(Components(string.Join(',', deep))));
        Assert.Throws<JsonException>(() => surface.Apply(new string(' ', 65537)));
        Assert.Throws<JsonException>(() => surface.Apply(Update.Replace("Done", new string('x', 2049))));
    }

    [Theory]
    [InlineData("""{"id":"root","component":"Image","url":"https://example.invalid/image"}""")]
    [InlineData("""{"id":"root","component":"Text","text":{"@call":"x"}}""")]
    [InlineData("""{"id":"root","component":"Text","text":"a","text":"b"}""")]
    [InlineData("""{"id":"root","component":"Text","text":{"@path":"/a/b"}}""")]
    [InlineData("""{"id":"root","component":"Text","text":"\uD800"}""")]
    [InlineData("""{"id":"root","component":"Button","action":{"functionCall":{"@call":"x"}},"child":"label"}""")]
    [InlineData("""{"id":"root","component":"Button","action":{"event":{"name":"ok"}},"child":"b"},{"id":"b","component":"Divider"}""")]
    [InlineData("""{"id":"root","component":"Column","children":["root"]}""")]
    [InlineData("""{"id":"a","component":"Card","child":"b"},{"id":"b","component":"Card","child":"a"}""")]
    [InlineData("""{"id":"root","component":"Column","children":["child","child"]}""")]
    [InlineData("""{"id":"root","component":"Divider"},{"id":"root","component":"Divider"}""")]
    [InlineData("""{"id":"root","component":"Divider","@catalogId":"x"}""")]
    public void InvalidUpdateLeavesPreviousSnapshotIntact(string invalid)
    {
        var surface = new A2UiSurface();
        surface.Apply(Create);
        var root = surface.Root;
        var changes = 0;
        surface.Changed += (_, _) => changes++;
        Assert.Throws<JsonException>(() => surface.Apply(Components(invalid)));
        Assert.Same(root, surface.Root);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(Create)]
    [InlineData("""{"version":"1.0","deleteSurface":{"surfaceId":"other"}}""")]
    [InlineData("""{"version":"1.0","deleteSurface":{"surfaceId":"demo"},"updateComponents":{}}""")]
    [InlineData("""{"version":"1.0","callRendererFunction":{"surfaceId":"demo"}}""")]
    [InlineData("""{"version":"v0.9","deleteSurface":{"surfaceId":"demo"}}""")]
    public void RejectsUnexpectedEnvelopes(string json)
    {
        var surface = new A2UiSurface();
        surface.Apply(Create);
        Assert.Throws<JsonException>(() => surface.Apply(json));
        Assert.Equal("demo", surface.SurfaceId);
    }
}
