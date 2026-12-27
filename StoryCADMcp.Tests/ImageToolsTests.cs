using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADMcp.Tools;

namespace StoryCADMcp.Tests;

[TestClass]
public class ImageToolsTests
{
    // A 1x1 PNG
    private const string Png =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    private readonly ImageService _images = Ioc.Default.GetRequiredService<ImageService>();
    private string _png = null!;

    [TestInitialize]
    public async Task Setup()
    {
        await TestDataSetup.CreateTestOutline("Image Test Outline");
        _png = WriteFile("portrait.png", Convert.FromBase64String(Png));
    }

    [TestMethod]
    [DataRow(StoryItemType.Character)]
    [DataRow(StoryItemType.Setting)]
    [DataRow(StoryItemType.Scene)]
    [DataRow(StoryItemType.Notes)]
    public async Task ImageTools_AddCaptionRemove_SurviveSaveAndOpen(StoryItemType type)
    {
        var guid = AddElement(type);

        var added = await ImageTools.AddImage(TestDataSetup.Api, _images, guid, _png, "First");
        await SaveAndReopen();

        Assert.IsFalse(added.StartsWith("Error:"), added);
        using var addedJson = JsonDocument.Parse(added);
        var imageId = addedJson.RootElement.GetProperty("imageId").GetString()!;
        Assert.AreEqual("image/png", addedJson.RootElement.GetProperty("contentType").GetString());
        var image = ReadImages(guid).Single();
        Assert.AreEqual(Guid.Parse(imageId), image.Id);
        Assert.AreEqual(Png, image.ImageData);
        Assert.AreEqual("portrait.png", image.FileName);
        Assert.AreEqual("First", image.Caption);

        var updated = ImageTools.UpdateImageCaption(TestDataSetup.Api, guid, imageId, "Second");
        await SaveAndReopen();
        Assert.IsFalse(updated.StartsWith("Error:"), updated);
        Assert.AreEqual("Second", ReadImages(guid).Single().Caption);

        var removed = ImageTools.RemoveImage(TestDataSetup.Api, guid, imageId);
        await SaveAndReopen();
        Assert.IsFalse(removed.StartsWith("Error:"), removed);
        Assert.AreEqual(0, ReadImages(guid).Count);
    }

    [TestMethod]
    public async Task AddImage_WithoutCaption_StoresEmptyText()
    {
        var guid = AddElement(StoryItemType.Character);

        await ImageTools.AddImage(TestDataSetup.Api, _images, guid, _png);

        Assert.AreEqual(string.Empty, ReadImages(guid).Single().Caption);
    }

    [TestMethod]
    public async Task AddImage_ToFolder_ReturnsErrorAndAddsNothing()
    {
        var guid = AddElement(StoryItemType.Folder);

        var result = await ImageTools.AddImage(TestDataSetup.Api, _images, guid, _png);

        StringAssert.StartsWith(result, "Error:");
        StringAssert.Contains(result, "Element does not support images.");
        Assert.AreEqual(0, ReadImages(guid).Count);
    }

    [TestMethod]
    public async Task AddImage_MissingFile_ReturnsErrorAndAddsNothing()
    {
        var guid = AddElement(StoryItemType.Character);

        var result = await ImageTools.AddImage(TestDataSetup.Api, _images, guid,
            Path.Combine(TestDataSetup.TempDir, "missing.png"));

        StringAssert.StartsWith(result, "Error: File not found:");
        Assert.AreEqual(0, ReadImages(guid).Count);
    }

    [TestMethod]
    public async Task AddImage_UnreadableFile_ReturnsErrorAndAddsNothing()
    {
        var guid = AddElement(StoryItemType.Character);

        string result;
        using (new FileStream(_png, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            result = await ImageTools.AddImage(TestDataSetup.Api, _images, guid, _png);

        StringAssert.StartsWith(result, "Error: Cannot read");
        Assert.AreEqual(0, ReadImages(guid).Count);
    }

    [TestMethod]
    public async Task AddImage_TextNamedPng_ReturnsErrorAndAddsNothing()
    {
        var guid = AddElement(StoryItemType.Character);
        var path = WriteFile("text.png", "not a picture"u8.ToArray());

        var result = await ImageTools.AddImage(TestDataSetup.Api, _images, guid, path);

        StringAssert.StartsWith(result, "Error: Not a picture StoryCAD can store:");
        Assert.AreEqual(0, ReadImages(guid).Count);
    }

    [TestMethod]
    public async Task AddImage_PngNamedJpg_StoresTypeOfContents()
    {
        var guid = AddElement(StoryItemType.Character);
        var path = WriteFile("photo.jpg", Convert.FromBase64String(Png));

        await ImageTools.AddImage(TestDataSetup.Api, _images, guid, path);

        Assert.AreEqual("image/png", ReadImages(guid).Single().ContentType);
    }

    [TestMethod]
    public async Task AddImage_LargePicture_IsMadeSmaller()
    {
        var guid = AddElement(StoryItemType.Character);
        var bmp = CreateBmp(3000, 10);
        var path = WriteFile("large.bmp", bmp);

        await ImageTools.AddImage(TestDataSetup.Api, _images, guid, path);

        var image = ReadImages(guid).Single();
        Assert.AreEqual("image/webp", image.ContentType);
        Assert.IsTrue(ImageService.GetBytes(image).Length < bmp.Length);
    }

    [TestMethod]
    public async Task ImageTools_UnknownImageId_ReturnErrorAndChangeNothing()
    {
        var guid = AddElement(StoryItemType.Character);
        await ImageTools.AddImage(TestDataSetup.Api, _images, guid, _png, "Kept");
        var unknown = Guid.NewGuid().ToString();

        var updated = ImageTools.UpdateImageCaption(TestDataSetup.Api, guid, unknown, "x");
        var removed = ImageTools.RemoveImage(TestDataSetup.Api, guid, unknown);

        StringAssert.Contains(updated, "No image with Id");
        StringAssert.Contains(removed, "No image with Id");
        Assert.AreEqual("Kept", ReadImages(guid).Single().Caption);
    }

    [TestMethod]
    public async Task ImageTools_InvalidGuid_ReturnError()
    {
        var guid = AddElement(StoryItemType.Character);

        StringAssert.StartsWith(await ImageTools.AddImage(TestDataSetup.Api, _images, "bad", _png), "Error: Invalid GUID");
        StringAssert.StartsWith(ImageTools.UpdateImageCaption(TestDataSetup.Api, guid, "bad", "x"), "Error: Invalid image ID");
        StringAssert.StartsWith(ImageTools.RemoveImage(TestDataSetup.Api, guid, "bad"), "Error: Invalid image ID");
    }

    [TestMethod]
    public async Task ImageTools_NoOutline_ReturnError()
    {
        TestDataSetup.Api.CurrentModel = null;
        var id = Guid.NewGuid().ToString();
        const string expected = "Error: No outline is currently open. Call open_outline first.";

        Assert.AreEqual(expected, await ImageTools.AddImage(TestDataSetup.Api, _images, id, _png));
        Assert.AreEqual(expected, ImageTools.UpdateImageCaption(TestDataSetup.Api, id, id, "x"));
        Assert.AreEqual(expected, ImageTools.RemoveImage(TestDataSetup.Api, id, id));
    }

    private static string AddElement(StoryItemType type)
    {
        var overview = TestDataSetup.Api.CurrentModel.StoryElements.OfType<OverviewModel>().First();
        var added = TestDataSetup.Api.AddElement(type, overview.Uuid.ToString(), "Pictured");
        Assert.IsTrue(added.IsSuccess, added.ErrorMessage);
        return added.Payload.ToString();
    }

    private static List<StoryImage> ReadImages(string guid)
    {
        var element = ReadTools.GetElement(TestDataSetup.Api, guid, includeImageData: true);
        using var json = JsonDocument.Parse(element);
        return json.RootElement.GetProperty("Images").Deserialize<List<StoryImage>>()!;
    }

    private static async Task SaveAndReopen()
    {
        var path = Path.Combine(TestDataSetup.TempDir, "images.stbx");
        StringAssert.Contains(await OutlineTools.SaveOutline(TestDataSetup.Api, path), "Outline saved");
        OutlineTools.CloseOutline(TestDataSetup.Api);
        StringAssert.Contains(await OutlineTools.OpenOutline(TestDataSetup.Api, path), "Outline opened");
    }

    private static string WriteFile(string name, byte[] bytes)
    {
        var path = Path.Combine(TestDataSetup.TempDir, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>An uncompressed 24-bit BMP, all black.</summary>
    private static byte[] CreateBmp(int width, int height)
    {
        var dataSize = (width * 3 + 3) / 4 * 4 * height;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("BM"u8);
        writer.Write(54 + dataSize);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(dataSize);
        writer.Write(new byte[16 + dataSize]);
        return stream.ToArray();
    }
}
