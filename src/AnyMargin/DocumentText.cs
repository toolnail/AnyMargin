using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace AnyMargin
{
    internal sealed class DocumentText
    {
        internal const int Limit = 24000;
        private const int XmlLimit = 8 * 1024 * 1024;
        private const string Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private const string Presentation = "http://schemas.openxmlformats.org/presentationml/2006/main";
        private const string OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly HashSet<string> PlainText = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".txt", ".md", ".markdown", ".mdown", ".rst", ".adoc", ".csv", ".tsv", ".json", ".xml", ".yaml", ".yml", ".html", ".log", ".tex" };

        internal string Content { get; }
        internal bool Truncated { get; }

        private DocumentText(string value)
        {
            Truncated = value.Length > Limit;
            int length = Math.Min(value.Length, Limit);
            if (length > 0 && char.IsHighSurrogate(value[length - 1])) length--;
            Content = value.Substring(0, length).Trim();
        }

        internal static bool Supports(string path)
        {
            string extension = Path.GetExtension(path);
            if (string.IsNullOrEmpty(extension)) return false;
            return PlainText.Contains(extension) || IsWord(extension) || extension.Equals(".pptx", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".pptm", StringComparison.OrdinalIgnoreCase);
        }

        internal static DocumentText Read(string path)
        {
            if (path == null || !Supports(path)) return null;
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    string extension = Path.GetExtension(path);
                    if (PlainText.Contains(extension))
                    {
                        using (var reader = new StreamReader(file, new UTF8Encoding(false, true), true))
                        {
                            var chars = new char[Limit + 1];
                            return new DocumentText(new string(chars, 0, reader.ReadBlock(chars, 0, chars.Length)));
                        }
                    }
                    using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
                    {
                        var buffer = new StringBuilder();
                        if (IsWord(extension))
                            AppendXml(archive.GetEntry("word/document.xml"), Word, buffer);
                        else
                            foreach (var entry in SlideEntries(archive))
                            {
                                if (buffer.Length > Limit) break;
                                if (buffer.Length > 0) Append(buffer, "\n\n");
                                AppendXml(entry, Drawing, buffer);
                            }
                        return new DocumentText(buffer.ToString());
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException ||
                error is XmlException || error is ArgumentException || error is NotSupportedException) { return null; }
        }

        private static bool IsWord(string extension) => extension.Equals(".docx", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".docm", StringComparison.OrdinalIgnoreCase);

        private static void AppendXml(ZipArchiveEntry entry, string ns, StringBuilder output)
        {
            if (entry == null) throw new InvalidDataException();
            using (var data = entry.Open())
            using (var xml = XmlReader.Create(data, SafeXml()))
            {
                xml.Read();
                while (!xml.EOF && output.Length <= Limit)
                {
                    if (xml.NamespaceURI == ns)
                    {
                        if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "t")
                        {
                            Append(output, xml.ReadElementContentAsString());
                            continue;
                        }
                        if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "p" ||
                            xml.NodeType == XmlNodeType.Element && xml.LocalName == "br") Append(output, "\n");
                        if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "tab") Append(output, "\t");
                    }
                    xml.Read();
                }
            }
        }

        private static IEnumerable<ZipArchiveEntry> SlideEntries(ZipArchive archive)
        {
            var presentation = LoadMetadata(archive.GetEntry("ppt/presentation.xml"));
            var relationships = LoadMetadata(archive.GetEntry("ppt/_rels/presentation.xml.rels"));
            var targets = new Dictionary<string, string>(StringComparer.Ordinal);
            var baseAddress = new Uri("https://package.invalid/ppt/presentation.xml");
            foreach (XmlElement relationship in relationships.GetElementsByTagName("Relationship", PackageRelationships))
            {
                if (relationship.GetAttribute("TargetMode") == "External" ||
                    relationship.GetAttribute("Type") != OfficeRelationships + "/slide") continue;
                if (Uri.TryCreate(baseAddress, relationship.GetAttribute("Target"), out var part) &&
                    part.Host == baseAddress.Host && part.AbsolutePath.StartsWith("/ppt/slides/", StringComparison.Ordinal))
                    targets[relationship.GetAttribute("Id")] = Uri.UnescapeDataString(part.AbsolutePath.Substring(1));
            }
            foreach (XmlElement slide in presentation.GetElementsByTagName("sldId", Presentation))
                if (targets.TryGetValue(slide.GetAttribute("id", OfficeRelationships), out string target)) yield return archive.GetEntry(target);
        }

        private static XmlDocument LoadMetadata(ZipArchiveEntry entry)
        {
            if (entry == null || entry.Length > XmlLimit) throw new InvalidDataException();
            using (var data = entry.Open())
            using (var xml = XmlReader.Create(data, SafeXml()))
            {
                var document = new XmlDocument { XmlResolver = null };
                document.Load(xml);
                return document;
            }
        }

        private static XmlReaderSettings SafeXml() => new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = XmlLimit
        };

        private static void Append(StringBuilder output, string value)
        {
            int take = Math.Min(value.Length, Limit + 1 - output.Length);
            if (take > 0) output.Append(value, 0, take);
        }
    }
}
