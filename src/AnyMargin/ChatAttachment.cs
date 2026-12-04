using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace AnyMargin
{
    internal static class ChatAttachment
    {
        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf", [".doc"] = "application/msword", [".ppt"] = "application/vnd.ms-powerpoint",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".docm"] = "application/vnd.ms-word.document.macroenabled.12", [".pptm"] = "application/vnd.ms-powerpoint.presentation.macroenabled.12",
            [".xls"] = "application/vnd.ms-excel", [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".xlsm"] = "application/vnd.ms-excel.sheet.macroenabled.12", [".tsv"] = "text/tab-separated-values",
            [".txt"] = "text/plain", [".md"] = "text/markdown", [".markdown"] = "text/markdown", [".csv"] = "text/csv",
            [".mdown"] = "text/markdown", [".rst"] = "text/plain", [".adoc"] = "text/plain",
            [".json"] = "application/json", [".xml"] = "application/xml", [".rtf"] = "application/rtf", [".html"] = "text/html",
            [".yaml"] = "application/yaml", [".yml"] = "application/yaml", [".log"] = "text/plain", [".tex"] = "application/x-tex",
            [".odt"] = "application/vnd.oasis.opendocument.text", [".odp"] = "application/vnd.oasis.opendocument.presentation",
            [".ods"] = "application/vnd.oasis.opendocument.spreadsheet", [".epub"] = "application/epub+zip",
            [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
            [".gif"] = "image/gif", [".bmp"] = "image/bmp", [".tiff"] = "image/tiff"
        };

        // Keep the local path in the host and the browser's native file-picker protocol.
        internal static string LocalDocument(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 4 || path[1] != ':' ||
                (path[2] != '\\' && path[2] != '/')) return null;
            try
            {
                return DocumentFile.FromSelection(path)?.Path;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException) { return null; }
        }

        internal static async Task<bool> Attach(CoreWebView2 browser, string path, Func<bool> isCurrent)
        {
            path = LocalDocument(path);
            if (path == null || !isCurrent()) return false;
            string page = browser.Source;
            ChatProvider provider = null;
            foreach (var candidate in ChatProvider.All)
                if (candidate.IsOfficialPage(page)) { provider = candidate; break; }
            if (provider == null) return false;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            string handle = null;
            try
            {
                var lookup = new EvaluationRequest
                {
                    Expression = FileInputScript(provider, page, extension,
                        MimeTypes.TryGetValue(extension, out string mime) ? mime : "application/octet-stream")
                };
                var match = Deserialize<EvaluationResult>(await browser.CallDevToolsProtocolMethodAsync("Runtime.evaluate", Json(lookup)));
                handle = match?.Result?.ObjectId;
                if (handle == null || !isCurrent() || browser.Source != page || !File.Exists(path)) return false;
                // The remote node belongs to this page's renderer. Let Chromium expose a normal
                // File, even for large documents, without copying their contents through script.
                await browser.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles", Json(new FileRequest
                {
                    ObjectId = handle, Files = new[] { path }
                }));
                if (!isCurrent() || browser.Source != page) return false;
                var result = Deserialize<DeliveryResult>(await browser.CallDevToolsProtocolMethodAsync(
                    "Runtime.callFunctionOn", Json(new DeliveryRequest
                    {
                        ObjectId = handle,
                        Function = "function () { return this.__anyMarginDrop ? this.__anyMarginDrop() : true; }"
                    })));
                return result?.Result?.Value == true && isCurrent() && browser.Source == page;
            }
            catch (Exception error) when (error is COMException || error is InvalidOperationException ||
                error is SerializationException || error is ArgumentException) { return false; }
            finally
            {
                if (handle != null)
                {
                    try { await browser.CallDevToolsProtocolMethodAsync("Runtime.releaseObject", Json(new RemoteObject { ObjectId = handle })); }
                    catch (Exception error) when (error is COMException || error is InvalidOperationException || error is ArgumentException) { }
                }
            }
        }

        internal static string FileInputScript(ChatProvider provider, string page, string extension, string mime) =>
            @"((provider, origin, page, extension, mime) => {
                if (location.origin !== origin || location.href !== page) return null;
                " + ChatComposer.EditorLookup + @"
                const editor = findEditor(provider);
                if (!editor) return null;
                const accepts = input => {
                    const tokens = input.accept.toLowerCase().split(',').map(token => token.trim()).filter(Boolean);
                    return !tokens.length || tokens.some(token => token === extension || token === mime ||
                        (extension === '.md' && token === 'text/plain') ||
                        token === '*/*' || (token.endsWith('/*') && mime.startsWith(token.slice(0, -1))));
                };
                const candidates = [...document.querySelectorAll('input[type=file]')]
                    .filter(input => !input.hasAttribute('capture') && !input.hasAttribute('webkitdirectory'));
                const choose = inputs => {
                    const eligible = inputs.filter(accepts);
                    if (eligible.length !== 1) return null;
                    const input = eligible[0];
                    return input.matches(':disabled') || input.closest('[aria-disabled=true]') || input.files.length ? null : input;
                };
                const section = editor.closest('form, [data-testid=""composer""], [data-testid=""chat-input-container""]');
                const preferred = candidates.filter(input => (provider === 'chatgpt' && input.id === 'file-upload' &&
                    (!input.form || input.form.contains(editor))) ||
                    (section && (section.contains(input) || input.form === section)));
                if (preferred.length) return choose(preferred);
                for (let ancestor = editor.parentElement, depth = 0; ancestor && depth < 4; ancestor = ancestor.parentElement, depth++) {
                    if (ancestor.matches('main, body, html, [role=main]')) break;
                    const scoped = candidates.filter(input => ancestor.contains(input) && !input.closest('form'));
                    if (scoped.length) return choose(scoped);
                }

                // Some sites create the picker only after a menu opens. Keep the temporary
                // input detached, recheck the identified editor, and offer exactly one drop.
                // An ignored drop stays unconfirmed. Never follow it with another upload.
                const staging = document.createElement('input');
                staging.type = 'file';
                staging.__anyMarginDrop = () => {
                    const current = () => location.origin === origin && location.href === page &&
                        !staging.isConnected && findEditor(provider) === editor;
                    if (!current() || staging.files.length !== 1) return false;
                    const dataTransfer = new DataTransfer();
                    dataTransfer.items.add(staging.files[0]);
                    const rect = editor.getBoundingClientRect();
                    const fire = type => editor.dispatchEvent(new DragEvent(type, {
                        bubbles: true, cancelable: true, composed: true, dataTransfer,
                        clientX: rect.left + rect.width / 2, clientY: rect.top + rect.height / 2
                    }));
                    fire('dragenter');
                    if (!current()) return false;
                    fire('dragover');
                    if (!current()) return false;
                    const handled = !fire('drop');
                    if (!handled) fire('dragleave');
                    return handled;
                };
                return staging;
            })(" + Json(provider.Id) + "," + Json(provider.Origin) + "," + Json(page) + "," + Json(extension) + "," + Json(mime) + ")";

        private static string Json<T>(T value)
        {
            using (var output = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(output, value);
                return Encoding.UTF8.GetString(output.ToArray());
            }
        }

        private static T Deserialize<T>(string value)
        {
            using (var source = new MemoryStream(Encoding.UTF8.GetBytes(value)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(source);
        }

        [DataContract] private sealed class EvaluationRequest
        { [DataMember(Name = "expression")] public string Expression { get; set; } }
        [DataContract] private sealed class EvaluationResult
        { [DataMember(Name = "result")] public RemoteObject Result { get; set; } }
        [DataContract] private class RemoteObject
        { [DataMember(Name = "objectId")] public string ObjectId { get; set; } }
        [DataContract] private sealed class FileRequest : RemoteObject
        { [DataMember(Name = "files")] public string[] Files { get; set; } }
        [DataContract] private sealed class DeliveryRequest : RemoteObject
        { [DataMember(Name = "functionDeclaration")] public string Function { get; set; } }
        [DataContract] private sealed class DeliveryResult
        { [DataMember(Name = "result")] public BooleanResult Result { get; set; } }
        [DataContract] private sealed class BooleanResult
        { [DataMember(Name = "value")] public bool Value { get; set; } }
    }
}
