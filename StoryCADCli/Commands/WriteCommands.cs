using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADLib.Services.API;

namespace StoryCADCli.Commands;

public static class WriteCommands
{
    public static async Task<int> Add(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 3)
        {
            Program.WriteError("Usage: add <type> <parent-guid> <name>");
            return 1;
        }

        if (!Enum.TryParse<StoryItemType>(args[0], true, out var elementType))
        {
            Program.WriteError($"Invalid element type: {args[0]}. Valid: Problem, Character, Setting, Scene, Folder, Section, Web, Notes");
            return 1;
        }

        var parentGuid = args[1];
        var name = args[2];

        var result = api.AddElement(elementType, parentGuid, name);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Element added but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { guid = result.Payload.ToString(), name, type = elementType.ToString() });
        return 0;
    }

    public static async Task<int> Update(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 3)
        {
            Program.WriteError("Usage: update <guid> <property> <value>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var guid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        var propertyName = args[1];
        var value = string.Join(" ", args.Skip(2));

        var result = api.UpdateElementProperty(guid, propertyName, value);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Property updated but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { guid = guid.ToString(), property = propertyName, updated = true });
        return 0;
    }

    public static async Task<int> Delete(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 1)
        {
            Program.WriteError("Usage: delete <guid>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var guid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        var result = await api.DeleteElement(guid);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Element deleted but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { guid = guid.ToString(), deleted = true });
        return 0;
    }

    public static async Task<int> LinkCast(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 2)
        {
            Program.WriteError("Usage: link-cast <scene-guid> <character-guid>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var sceneGuid))
        {
            Program.WriteError($"Invalid scene GUID: {args[0]}");
            return 1;
        }

        if (!Guid.TryParse(args[1], out var charGuid))
        {
            Program.WriteError($"Invalid character GUID: {args[1]}");
            return 1;
        }

        var result = api.AddCastMember(sceneGuid, charGuid);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Cast linked but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { scene = sceneGuid.ToString(), character = charGuid.ToString(), linked = true });
        return 0;
    }

    public static async Task<int> AddRelationship(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 3)
        {
            Program.WriteError("Usage: add-relationship <source-guid> <target-guid> <description>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var sourceGuid))
        {
            Program.WriteError($"Invalid source GUID: {args[0]}");
            return 1;
        }

        if (!Guid.TryParse(args[1], out var targetGuid))
        {
            Program.WriteError($"Invalid target GUID: {args[1]}");
            return 1;
        }

        var description = string.Join(" ", args.Skip(2));

        var result = api.AddRelationship(sourceGuid, targetGuid, description, mirror: true);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Relationship added but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { source = sourceGuid.ToString(), target = targetGuid.ToString(), description, linked = true });
        return 0;
    }

    public static async Task<int> AddImage(StoryCADApi api, ImageService images, string outlinePath, string[] args)
    {
        if (args.Length < 2)
        {
            Program.WriteError("Usage: add-image <element-guid> <file> [caption]");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var guid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        var path = args[1];
        if (!File.Exists(path))
        {
            Program.WriteError($"File not found: {path}");
            return 1;
        }

        var bytes = await File.ReadAllBytesAsync(path);

        // No file name: with one, DetectContentType trusts its ending.
        if (ImageService.DetectContentType(null, bytes) == "application/octet-stream")
        {
            Program.WriteError($"Not a picture StoryCAD can store: {path}. Use a PNG, JPEG, GIF, BMP or WebP file.");
            return 1;
        }

        var image = images.CreateFromBytes(bytes, Path.GetFileName(path));
        image.ContentType = ImageService.DetectContentType(null, ImageService.GetBytes(image));
        image.Caption = string.Join(" ", args.Skip(2));

        var result = api.AddImage(guid, image);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Image added but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new
        {
            guid = guid.ToString(),
            imageId = image.Id.ToString(),
            contentType = image.ContentType,
            fileName = image.FileName,
            caption = image.Caption
        });
        return 0;
    }

    public static async Task<int> UpdateImageCaption(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 2)
        {
            Program.WriteError("Usage: image-caption <element-guid> <image-id> [caption]");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var guid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        if (!Guid.TryParse(args[1], out var imageId))
        {
            Program.WriteError($"Invalid image ID: {args[1]}");
            return 1;
        }

        // No caption clears it.
        var caption = string.Join(" ", args.Skip(2));

        var result = api.UpdateImageCaption(guid, imageId, caption);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Caption updated but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { guid = guid.ToString(), imageId = imageId.ToString(), caption, updated = true });
        return 0;
    }

    public static async Task<int> RemoveImage(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 2)
        {
            Program.WriteError("Usage: remove-image <element-guid> <image-id>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var guid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        if (!Guid.TryParse(args[1], out var imageId))
        {
            Program.WriteError($"Invalid image ID: {args[1]}");
            return 1;
        }

        var result = api.RemoveImage(guid, imageId);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Image removed but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { guid = guid.ToString(), imageId = imageId.ToString(), removed = true });
        return 0;
    }

    public static async Task<int> ApplyBeats(StoryCADApi api, string outlinePath, string[] args)
    {
        if (args.Length < 2)
        {
            Program.WriteError("Usage: apply-beats <problem-guid> <beat-sheet-name>");
            return 1;
        }

        if (!Guid.TryParse(args[0], out var problemGuid))
        {
            Program.WriteError($"Invalid GUID: {args[0]}");
            return 1;
        }

        var beatSheetName = string.Join(" ", args.Skip(1));

        var result = api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);
        if (!result.IsSuccess) { Program.WriteError(result.ErrorMessage); return 1; }

        var saveResult = await api.WriteOutline(outlinePath);
        if (!saveResult.IsSuccess) { Program.WriteError($"Beats applied but save failed: {saveResult.ErrorMessage}"); return 1; }

        Program.WriteJson(new { problem = problemGuid.ToString(), beatSheet = beatSheetName, applied = true });
        return 0;
    }
}
