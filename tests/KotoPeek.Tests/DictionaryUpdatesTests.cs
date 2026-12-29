using KotoPeek.Lookup;
using KotoPeek.Tests.Fakes;

namespace KotoPeek.Tests;

public sealed class DictionaryUpdatesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly TemporaryFolder _served = new();
    private readonly Dictionaries _dictionaries = new();
    private readonly FakeDownloadPage _page = new() { Revision = "2" };
    private readonly DictionaryUpdates _updates;
    private readonly string _installed;

    public DictionaryUpdatesTests()
    {
        _installed = TestDictionary.WriteWords(
            _folder.PathOf("mine.zip"),
            TestDictionary.Index("Words", "1", canUpdate: true),
            TestDictionary.Fish);
        _dictionaries.Load(_folder.Root, _folder.PathOf("index"), _ => { });
        _updates = new DictionaryUpdates(_dictionaries, _page);
        _page.Zip = CreateDownload("Words");
    }

    public void Dispose()
    {
        _folder.Dispose();
        _served.Dispose();
    }

    [Fact]
    public void ContactsNobodyUnasked()
    {
        Assert.Equal("1 installed", _updates.Status);
        Assert.Empty(_page.Requests);
    }

    [Fact]
    public async Task SaysWhenThereIsNothingNew()
    {
        _page.Revision = "1";

        await _updates.CheckAsync();

        Assert.False(_updates.HasUpdate);
        Assert.Equal("No new versions", _updates.Status);
    }

    [Fact]
    public async Task UsesTheNewVersionRightAway()
    {
        await _updates.CheckAsync();
        Assert.True(_updates.HasUpdate);

        await _updates.UpdateAsync();

        Assert.False(_updates.HasUpdate);
        Assert.Equal("1 dictionary updated", _updates.Status);
        Assert.Equal("2", _dictionaries.Installed.Single().Revision);
        Assert.Single(_dictionaries.LookUp("魚", "さかな").Words);
        Assert.Single(Directory.GetFiles(_folder.PathOf("index"))); // the old index is gone
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepsTheOldVersionWhenTheDownloadIsWrong(bool isCutOff)
    {
        _page.Zip = isCutOff ? _page.Zip[..(_page.Zip.Length / 2)] : CreateDownload("Something else");
        await _updates.CheckAsync();

        await _updates.UpdateAsync();

        Assert.Equal("0 of 1 updated", _updates.Status);
        Assert.Equal("1", _dictionaries.Installed.Single().Revision);
        Assert.Single(_dictionaries.LookUp("魚", "さかな").Words);
        Assert.False(File.Exists(_installed + ".new"));
    }

    [Fact]
    public async Task OnlyUsesSecureAddresses()
    {
        _page.ZipUrl = "http://dictionary.example/new.zip";

        await _updates.CheckAsync();

        Assert.False(_updates.HasUpdate);
    }

    [Fact]
    public async Task SaysWhenItIsOffline()
    {
        _page.Fails = true;

        await _updates.CheckAsync();

        Assert.Equal("1 dictionary can't be checked right now", _updates.Status);
    }

    private byte[] CreateDownload(string title)
    {
        string index = TestDictionary.Index(title, "2", canUpdate: true);
        return File.ReadAllBytes(TestDictionary.WriteWords(_served.PathOf("new.zip"), index, TestDictionary.Fish));
    }
}
