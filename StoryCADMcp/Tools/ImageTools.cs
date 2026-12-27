using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using StoryCADLib.Services;
using StoryCADLib.Services.API;

namespace StoryCADMcp.Tools;

[McpServerToolType]
public static class ImageTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [McpServerTool(Name = "add_image")]
    [Description("Adds a picture from a file on this computer to a Character, Setting, Scene or Notes element. A picture over 2048 pixels on its longer side is made smaller. Returns the imageId that update_image_caption and remove_image take. Call save_outline after to persist.")]
    public static async Task<string> AddImage(
        StoryCADApi api,
        ImageService images,
        [Description("GUID of the element to add the picture to")] string guid,
        [Description("Absolute path of a PNG, JPEG, GIF, BMP or WebP file")] string path,
        [Description("Optional caption for the picture")] string caption = "")
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        if (!Guid.TryParse(guid, out var element))
            return $"Error: Invalid GUID: {guid}";

        if (!File.Exists(path))
            return $"Error: File not found: {path}";

        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Error: Cannot read {path}: {ex.Message}";
        }

        // No file name: with one, DetectContentType trusts its ending.
        if (ImageService.DetectContentType(null, bytes) == "application/octet-stream")
            return $"Error: Not a picture StoryCAD can store: {path}. Use a PNG, JPEG, GIF, BMP or WebP file.";

        var image = images.CreateFromBytes(bytes, Path.GetFileName(path));
        image.ContentType = ImageService.DetectContentType(null, ImageService.GetBytes(image));
        image.Caption = caption ?? string.Empty;

        var result = api.AddImage(element, image);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        return JsonSerializer.Serialize(new
        {
            guid,
            imageId = image.Id.ToString(),
            contentType = image.ContentType,
            fileName = image.FileName,
            caption = image.Caption
        }, JsonOptions);
    }

    [McpServerTool(Name = "update_image_caption")]
    [Description("Changes the caption of a picture on an element. An empty caption clears it. Call save_outline after to persist.")]
    public static string UpdateImageCaption(
        StoryCADApi api,
        [Description("GUID of the element the picture is on")] string guid,
        [Description("Id of the picture, from add_image or from Images in get_element")] string imageId,
        [Description("The new caption")] string caption)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        if (!Guid.TryParse(guid, out var element))
            return $"Error: Invalid GUID: {guid}";

        if (!Guid.TryParse(imageId, out var image))
            return $"Error: Invalid image ID: {imageId}";

        var result = api.UpdateImageCaption(element, image, caption);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        return JsonSerializer.Serialize(new { guid, imageId, caption, updated = true }, JsonOptions);
    }

    [McpServerTool(Name = "remove_image")]
    [Description("Removes a picture from an element. Call save_outline after to persist.")]
    public static string RemoveImage(
        StoryCADApi api,
        [Description("GUID of the element the picture is on")] string guid,
        [Description("Id of the picture, from add_image or from Images in get_element")] string imageId)
    {
        if (api.CurrentModel == null)
            return "Error: No outline is currently open. Call open_outline first.";

        if (!Guid.TryParse(guid, out var element))
            return $"Error: Invalid GUID: {guid}";

        if (!Guid.TryParse(imageId, out var image))
            return $"Error: Invalid image ID: {imageId}";

        var result = api.RemoveImage(element, image);
        if (!result.IsSuccess) return $"Error: {result.ErrorMessage}";

        return JsonSerializer.Serialize(new { guid, imageId, removed = true }, JsonOptions);
    }
}
