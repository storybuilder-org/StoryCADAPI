using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Server;
using StoryCADLib.Models;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Reports;
using StoryCADLib.ViewModels;

namespace StoryCADMcp.Tools;

[McpServerToolType]
public static class ReadTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [McpServerTool(Name = "list_elements")]
    [Description("Lists all story elements in the open outline. Optionally filter by type: Problem, Character, Setting, Scene, Folder, Section, Web, Notes, StoryOverview, StoryWorld.")]
    public static string ListElements(
        StoryCADApi api,
        [Description("Optional element type filter (e.g. 'Character', 'Scene'). Omit to list all.")] string? type = null,
        [Description("When true, include each element's Description (RTF stripped to plain text). Defaults to false for a compact listing.")] bool includeDescription = false)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        // Reuse StoryCAD's own RTF stripper rather than returning raw {\rtf...}.
        var stripper = includeDescription ? new RichTextStripper() : null;
        object Project(StoryElement e) => includeDescription
            ? new
            {
                guid = e.Uuid.ToString(),
                name = e.Name,
                type = e.ElementType.ToString(),
                description = stripper!.StripRichTextFormat(e.Description ?? string.Empty)
            }
            : new
            {
                guid = e.Uuid.ToString(),
                name = e.Name,
                type = e.ElementType.ToString()
            };

        if (type != null && Enum.TryParse<StoryItemType>(type, true, out var typeFilter))
        {
            var result = api.GetElementsByType(typeFilter);
            if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

            return JsonSerializer.Serialize(result.Payload.Select(Project), JsonOptions);
        }

        var allResult = api.GetAllElements();
        if (!allResult.IsSuccess) return $"Error: {allResult.ErrorMessage}";

        return JsonSerializer.Serialize(allResult.Payload.Select(Project), JsonOptions);
    }

    [McpServerTool(Name = "get_element")]
    [Description("Gets full detail for a single story element by its GUID, including all properties and fields. Images are listed without their ImageData unless includeImageData is true.")]
    public static string GetElement(
        StoryCADApi api,
        [Description("The GUID of the element to retrieve")] string guid,
        [Description("When true, include the Base64 ImageData of each image. Defaults to false because image data is large.")] bool includeImageData = false)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        if (!Guid.TryParse(guid, out var parsedGuid))
            return $"Error: Invalid GUID: {guid}";

        var result = api.GetElement(parsedGuid);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        // GetElement returns serialized JSON as its payload
        var json = result.Payload?.ToString() ?? "null";
        return includeImageData ? json : RemoveImageData(json);
    }

    /// <summary>
    /// Removes the Base64 ImageData from each image of a serialized element. The other image fields stay.
    /// </summary>
    private static string RemoveImageData(string elementJson)
    {
        var element = JsonNode.Parse(elementJson);
        if (element?["Images"] is not JsonArray { Count: > 0 } images)
            return elementJson;

        foreach (var image in images)
            image?.AsObject().Remove("ImageData");

        return element.ToJsonString();
    }

    [McpServerTool(Name = "search_text")]
    [Description("Searches all text fields in the open outline for the given text. Returns matching elements and the fields that contain the text.")]
    public static string SearchText(
        StoryCADApi api,
        [Description("The text to search for across all element fields")] string text)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        var result = api.SearchForText(text);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        return JsonSerializer.Serialize(result.Payload, JsonOptions);
    }

    [McpServerTool(Name = "get_structure")]
    [Description("Returns the explorer tree hierarchy of the open outline, showing parent-child relationships between all elements.")]
    public static string GetStructure(StoryCADApi api)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        var tree = BuildTree(api.CurrentModel.ExplorerView);
        return JsonSerializer.Serialize(tree, JsonOptions);
    }

    [McpServerTool(Name = "get_problem_structure")]
    [Description("Returns the beat structure for a Problem element, showing its title, description, and all beats with their linked elements.")]
    public static string GetProblemStructure(
        StoryCADApi api,
        [Description("The GUID of the Problem element")] string guid)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        if (!Guid.TryParse(guid, out var parsedGuid))
            return $"Error: Invalid GUID: {guid}";

        var result = api.GetProblemStructure(parsedGuid);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        var (title, description, beats) = result.Payload;
        var output = new
        {
            title,
            description,
            beats = beats.Select((b, i) => new
            {
                index = i,
                beatTitle = b.BeatTitle,
                beatDescription = b.BeatDescription,
                linkedElement = b.LinkedElement?.ToString()
            })
        };
        return JsonSerializer.Serialize(output, JsonOptions);
    }

    [McpServerTool(Name = "get_beat_tree")]
    [Description("Reads the whole beat tree of the open outline in one call: the Story Problem and every Problem under it, one column each, in the order of the Beat Tree window. Column 1 is the Story Problem. Each column has its number, level, problemGuid, problemName, beatSheetName, beats (index from 0, title, description, element) and elementsOnNoBeat. To change a column, pass its problemGuid to apply_beat_sheet, assign_beat or another beat tool. Do not use the column number to find a column again: a change to the beats can change the order. Read the tree again when you need the new order, or after beats are added, moved, deleted or replaced by a beat sheet; putting an element on a beat changes no GUID and no beat index. In an old outline, a beat can still name an element that is in the trash; a Problem in the trash has no column. Returns an error when the outline has no Story Problem.")]
    public static string GetBeatTree(StoryCADApi api)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        var result = api.GetBeatTree();
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        return JsonSerializer.Serialize(result.Payload, JsonOptions);
    }

    private static object BuildTree(ObservableCollection<StoryNodeItem> nodes)
    {
        return nodes.Select(node => new
        {
            guid = node.Uuid.ToString(),
            name = node.Name,
            type = node.Type.ToString(),
            children = node.Children.Count > 0
                ? BuildTree(node.Children)
                : null
        });
    }
}
