using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Serialization;

namespace Vehicles.Core.Storage;

internal static class AtomicFile
{
    public static async Task WriteAsync(string path, string text, CancellationToken token)
    {
        string target = Path.GetFullPath(path);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, text, new UTF8Encoding(false), token);
            token.ThrowIfCancellationRequested();
            File.Move(temp, target, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
public sealed class JsonWorldFile : IWorldFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    public string Format => "JSON";
    public string Extension => "json";
    public Task SaveAsync(WorldDto world, string path, CancellationToken token = default)
    {
        WorldMapper.Validate(world);
        return AtomicFile.WriteAsync(path, JsonSerializer.Serialize(world, Options), token);
    }
    public async Task<WorldDto> LoadAsync(string path, CancellationToken token = default)
    {
        var text = await File.ReadAllTextAsync(path, token);
        var dto = JsonSerializer.Deserialize<WorldDto>(text, Options)
            ?? throw new InvalidDataException("Empty JSON document.");
        WorldMapper.Validate(dto);
        return dto;
    }
}
public sealed class XmlWorldFile : IWorldFile
{
    private static readonly XmlSerializer Serializer = new(typeof(WorldDto));
    public string Format => "XML";
    public string Extension => "xml";
    public Task SaveAsync(WorldDto world, string path, CancellationToken token = default)
    {
        WorldMapper.Validate(world);
        var text = new StringBuilder();
        // No declaration avoids claiming UTF-16 while writing UTF-8 bytes.
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
            Serializer.Serialize(writer, world);
        return AtomicFile.WriteAsync(path, text.ToString(), token);
    }
    public async Task<WorldDto> LoadAsync(string path, CancellationToken token = default)
    {
        var text = await File.ReadAllTextAsync(path, token);
        using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null
        });
        var dto = Serializer.Deserialize(reader) as WorldDto
            ?? throw new InvalidDataException("Empty XML document.");
        WorldMapper.Validate(dto);
        return dto;
    }
}
