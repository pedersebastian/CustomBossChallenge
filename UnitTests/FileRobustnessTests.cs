using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CustomBossChallenge.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Files and text that are damaged or crafted must never throw out of the code that reads them, hang it, or hide what
/// the mod has (#479): a past events cache with odd items in "lossy", a download that is far too big, and a pasted
/// code of nested brackets.
/// </summary>
public class FileRobustnessTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "CbcRobust-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    private static JObject EventWith(JToken lossy) => new()
    {
        ["formatVersion"] = 1, ["id"] = "Lych1", ["name"] = "Lych1", ["displayName"] = "Lych 1", ["bossType"] = "lych",
        ["start"] = 1_750_000_000_000, ["end"] = 1_750_000_000_001, ["lossy"] = lossy,
        ["standard"] = new JObject {["map"] = "Tutorial"}, ["elite"] = new JObject {["map"] = "Tutorial"}
    };

    private static string Bundle(JToken lossy) =>
        new JObject
        {
            ["formatVersion"] = 1, ["generated"] = "2026-11-12T06:00:00.000Z", ["license"] = "test",
            ["events"] = new JArray(EventWith(lossy))
        }.ToString(Formatting.None);

    private static MemoryStream Gzip(string text)
    {
        var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.Optimal, true)) gzip.Write(Encoding.UTF8.GetBytes(text));
        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData("[{}]")]
    [InlineData("[[]]")]
    [InlineData("[1]")]
    [InlineData("[null, \"dates\"]")]
    public void Odd_items_in_lossy_never_throw_out_of_Read(string lossy)
    {
        var read = PastEventsFormat.Read(Bundle(JToken.Parse(lossy)));

        // A refused file or a skipped item are both fine; an exception is not
        if (read.Value != null) Assert.True(read.Value.Events.Count <= 1);
    }

    [Fact]
    public void A_cache_that_throws_when_read_is_replaced_by_the_built_in_events()
    {
        var path = Path.Combine(folder, "boss-events.json");
        Directory.CreateDirectory(folder);
        // An odd item the format can't turn into a string; the built-in copy is a good bundle
        File.WriteAllText(path, Bundle(JToken.Parse("[{}]")));
        var warnings = new System.Collections.Generic.List<string>();
        var store = new PastEventsStore(path, () => Gzip(Bundle(new JArray())), warnings.Add);

        store.Load();

        Assert.NotNull(store.Current);
        Assert.NotEqual(PastEventsSource.None, store.Source);
    }

    [Fact]
    public async Task A_download_over_the_cap_is_refused_before_it_is_accepted()
    {
        Directory.CreateDirectory(folder);
        var store = new PastEventsStore(Path.Combine(folder, "boss-events.json"), () => Gzip(Bundle(new JArray())), _ => { });
        store.Load();
        var version = store.Version;
        var huge = new string(' ', PastEventsDownload.MaxBytes + 1);
        var client = new HttpClient(new Answer(huge));

        var (result, problem) = await PastEventsDownload.Run(client, store, PastEventsFormat.Url, TimeSpan.FromSeconds(30));

        Assert.Equal(PastEventsDownloadResult.Failed, result);
        Assert.Contains("big", problem);
        Assert.Equal(version, store.Version);
    }

    private sealed class Answer(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {Content = new StringContent(body, Encoding.UTF8, "application/json")});
    }

    [Fact]
    public void Eighty_thousand_nested_brackets_are_refused_at_once()
    {
        const int layers = 80_000;
        var text = new string('<', layers) + CodeFormat.Pack("{}") + new string('>', layers);
        var watch = Stopwatch.StartNew();

        var ok = CodeFormat.TryUnpack(text, out _, out _, out _);

        Assert.False(ok);
        // 80 000 layers took a second when each one cut a new string; a pass over the text takes a few milliseconds
        Assert.True(watch.ElapsedMilliseconds < 250, $"took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void A_code_in_a_few_layers_of_brackets_is_still_found()
    {
        var code = CodeFormat.Pack("{}");

        Assert.True(CodeFormat.TryUnpack(" <<" + code + ">> ", out _, out _, out _));
    }
}
