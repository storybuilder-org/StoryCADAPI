using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADMcp.Tools;

namespace StoryCADMcp.Tests;

[TestClass]
public class ReadToolsTests
{
    private List<Guid> _guids = null!;

    [TestInitialize]
    public async Task Setup()
    {
        _guids = await TestDataSetup.CreateTestOutline("Read Test Outline");
    }

    [TestMethod]
    public void ListElements_WithNoFilter_ReturnsAllElements()
    {
        var result = ReadTools.ListElements(TestDataSetup.Api);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsTrue(result.Contains("guid"));
        Assert.IsTrue(result.Contains("name"));
        Assert.IsTrue(result.Contains("type"));
    }

    [TestMethod]
    public void ListElements_WithTypeFilter_ReturnsFilteredElements()
    {
        var result = ReadTools.ListElements(TestDataSetup.Api, "StoryOverview");

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsTrue(result.Contains("StoryOverview"));
    }

    [TestMethod]
    public void ListElements_ByDefault_OmitsDescription()
    {
        var result = ReadTools.ListElements(TestDataSetup.Api);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsFalse(result.Contains("description"),
            $"Default listing should stay compact (no description field): {result}");
    }

    [TestMethod]
    public void ListElements_WithIncludeDescription_AddsDescriptionField()
    {
        var result = ReadTools.ListElements(TestDataSetup.Api, includeDescription: true);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsTrue(result.Contains("description"),
            $"includeDescription:true should add the description field: {result}");
    }

    [TestMethod]
    public void ListElements_WithIncludeDescription_StripsRtf()
    {
        var result = ReadTools.ListElements(TestDataSetup.Api, includeDescription: true);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsFalse(result.Contains("\\rtf"),
            $"Descriptions should be RTF-stripped, not raw control words: {result}");
    }

    [TestMethod]
    public void ListElements_WithNoOutline_ReturnsError()
    {
        TestDataSetup.Api.SetCurrentModel(null!);

        var result = ReadTools.ListElements(TestDataSetup.Api);

        Assert.IsTrue(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    public void GetElement_WithValidGuid_ReturnsElementDetail()
    {
        var guid = _guids[0].ToString();

        var result = ReadTools.GetElement(TestDataSetup.Api, guid);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.AreNotEqual("null", result);
    }

    [TestMethod]
    public void GetElement_WithInvalidGuid_ReturnsError()
    {
        var result = ReadTools.GetElement(TestDataSetup.Api, "not-a-guid");

        Assert.IsTrue(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    public void GetElement_WithNonexistentGuid_ReturnsError()
    {
        var result = ReadTools.GetElement(TestDataSetup.Api, Guid.NewGuid().ToString());

        Assert.IsTrue(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    [DataRow(StoryItemType.Character)]
    [DataRow(StoryItemType.Setting)]
    [DataRow(StoryItemType.Scene)]
    [DataRow(StoryItemType.Notes)]
    public void GetElement_WithImage_ReturnsImageDetailsWithoutImageData(StoryItemType type)
    {
        var (guid, image) = TestDataSetup.AddElementWithImage(type);

        var result = ReadTools.GetElement(TestDataSetup.Api, guid.ToString());

        Assert.IsFalse(result.StartsWith("Error:"), result);
        using var json = JsonDocument.Parse(result);
        var images = json.RootElement.GetProperty("Images");
        Assert.AreEqual(1, images.GetArrayLength());
        Assert.AreEqual(image.Id, images[0].GetProperty("Id").GetGuid());
        Assert.AreEqual(image.ContentType, images[0].GetProperty("ContentType").GetString());
        Assert.AreEqual(image.FileName, images[0].GetProperty("FileName").GetString());
        Assert.AreEqual(image.Caption, images[0].GetProperty("Caption").GetString());
        Assert.IsFalse(images[0].TryGetProperty("ImageData", out _), result);
    }

    [TestMethod]
    public void GetElement_WithIncludeImageData_ReturnsImageData()
    {
        var (guid, image) = TestDataSetup.AddElementWithImage(StoryItemType.Character);

        var result = ReadTools.GetElement(TestDataSetup.Api, guid.ToString(), includeImageData: true);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        using var json = JsonDocument.Parse(result);
        Assert.AreEqual(image.ImageData,
            json.RootElement.GetProperty("Images")[0].GetProperty("ImageData").GetString());
    }

    [TestMethod]
    public void SearchText_WithMatchingText_ReturnsResults()
    {
        // The outline name "Read Test Outline" should be searchable
        var result = ReadTools.SearchText(TestDataSetup.Api, "Read Test");

        Assert.IsFalse(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    public void SearchText_WithNoOutline_ReturnsError()
    {
        TestDataSetup.Api.SetCurrentModel(null!);

        var result = ReadTools.SearchText(TestDataSetup.Api, "anything");

        Assert.IsTrue(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    public void GetStructure_WithOpenOutline_ReturnsTree()
    {
        var result = ReadTools.GetStructure(TestDataSetup.Api);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        Assert.IsTrue(result.Contains("guid"));
        Assert.IsTrue(result.Contains("children"));
    }

    [TestMethod]
    public void GetStructure_WithNoOutline_ReturnsError()
    {
        TestDataSetup.Api.SetCurrentModel(null!);

        var result = ReadTools.GetStructure(TestDataSetup.Api);

        Assert.IsTrue(result.StartsWith("Error:"), result);
    }

    [TestMethod]
    public void GetBeatTree_WithStoryProblem_ReturnsColumns()
    {
        var api = TestDataSetup.Api;
        var overview = api.CurrentModel.StoryElements.OfType<OverviewModel>().First();
        var story = api.AddElement(StoryItemType.Problem, overview.Uuid.ToString(), "Story").Payload;
        var child = api.AddElement(StoryItemType.Problem, overview.Uuid.ToString(), "Child").Payload;
        var scene = api.AddElement(StoryItemType.Scene, overview.Uuid.ToString(), "Waiting").Payload;
        overview.StoryProblem = story;
        api.CreateBeat(story, "Empty", "Nothing here");
        api.CreateBeat(story, "Filled", "The child is here");
        api.AssignElementToBeat(story, 1, child);
        api.AddElementToProblem(story, scene);

        var result = ReadTools.GetBeatTree(api);

        Assert.IsFalse(result.StartsWith("Error:"), result);
        using var json = JsonDocument.Parse(result);
        var columns = json.RootElement.EnumerateArray().ToList();
        var expected = api.GetBeatTree().Payload;
        Assert.AreEqual(2, columns.Count);
        for (var i = 0; i < columns.Count; i++)
        {
            Assert.AreEqual(expected[i].Number, columns[i].GetProperty("number").GetInt32());
            Assert.AreEqual(expected[i].Level, columns[i].GetProperty("level").GetInt32());
            Assert.AreEqual(expected[i].ProblemGuid, columns[i].GetProperty("problemGuid").GetGuid());
            Assert.AreEqual(expected[i].ProblemName, columns[i].GetProperty("problemName").GetString());
            Assert.AreEqual(expected[i].BeatSheetName, columns[i].GetProperty("beatSheetName").GetString());
            var beats = columns[i].GetProperty("beats").EnumerateArray().ToList();
            CollectionAssert.AreEqual(expected[i].Beats.Select(b => b.Index).ToList(),
                beats.Select(b => b.GetProperty("index").GetInt32()).ToList());
            CollectionAssert.AreEqual(expected[i].Beats.Select(b => b.Title).ToList(),
                beats.Select(b => b.GetProperty("title").GetString()).ToList());
        }

        var storyBeats = columns[0].GetProperty("beats");
        Assert.AreEqual(JsonValueKind.Null, storyBeats[0].GetProperty("element").ValueKind);
        Assert.AreEqual(child, storyBeats[1].GetProperty("element").GetProperty("guid").GetGuid());
        var waiting = columns[0].GetProperty("elementsOnNoBeat")[0];
        Assert.AreEqual(scene, waiting.GetProperty("guid").GetGuid());
        Assert.AreEqual("Scene", waiting.GetProperty("type").GetString());
    }

    [TestMethod]
    public void GetBeatTree_NoStoryProblem_ReturnsError()
    {
        TestDataSetup.Api.CurrentModel.StoryElements.OfType<OverviewModel>().First().StoryProblem = Guid.Empty;

        var result = ReadTools.GetBeatTree(TestDataSetup.Api);

        StringAssert.StartsWith(result, "Error: This outline has no beat tree");
    }

    [TestMethod]
    public void GetBeatTree_NoOutline_ReturnsError()
    {
        TestDataSetup.Api.CurrentModel = null;

        var result = ReadTools.GetBeatTree(TestDataSetup.Api);

        Assert.AreEqual("Error: No outline is currently open. Call open_outline first.", result);
    }
}
