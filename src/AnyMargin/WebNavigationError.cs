using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace AnyMargin
{
    // WebView2 can return Unknown when Chromium cannot establish a proxy tunnel.
    // Retain only the error code for the main document, never URLs or headers.
    internal sealed class WebNavigationError
    {
        private static readonly Regex ErrorCode = new Regex(@"\Anet::ERR_[A-Z0-9_]{1,80}\z", RegexOptions.CultureInvariant);
        private string requestId;
        private CoreWebView2 browser;
        private Task transition = Task.CompletedTask;
        private bool requested;
        internal string Code { get; private set; }

        internal void Clear() { requestId = null; Code = null; }

        internal async Task Listen(CoreWebView2 browser, Func<bool> watch, Action<string> onError)
        {
            var frameTree = Read<PageFrameTree>(await browser.CallDevToolsProtocolMethodAsync("Page.getFrameTree", "{}"));
            string frameId = frameTree?.Tree?.Frame?.Id;
            if (string.IsNullOrEmpty(frameId)) return;

            var started = browser.GetDevToolsProtocolEventReceiver("Network.requestWillBeSent");
            var failed = browser.GetDevToolsProtocolEventReceiver("Network.loadingFailed");
            started.DevToolsProtocolEventReceived += (sender, args) =>
            {
                if (!watch()) return;
                var request = Read<DocumentRequest>(args.ParameterObjectAsJson);
                if (request?.Type != "Document" || request.FrameId != frameId) return;
                requestId = request.RequestId;
                Code = null;
            };
            failed.DevToolsProtocolEventReceived += (sender, args) =>
            {
                if (!watch() || requestId == null) return;
                var failure = Read<DocumentFailure>(args.ParameterObjectAsJson);
                if (failure?.RequestId != requestId || failure.Canceled || !ErrorCode.IsMatch(failure.ErrorText ?? "")) return;
                Code = failure.ErrorText;
                onError(Code);
            };
            this.browser = browser;
        }

        internal Task SetEnabled(bool enabled)
        {
            if (browser == null || requested == enabled) return transition;
            requested = enabled;
            transition = ChangeSubscription(transition, enabled);
            return transition;
        }

        private async Task ChangeSubscription(Task previous, bool enabled)
        {
            await previous;
            try
            {
                await browser.CallDevToolsProtocolMethodAsync(enabled ? "Network.enable" : "Network.disable",
                    enabled ? "{\"maxPostDataSize\":0}" : "{}");
            }
            catch (Exception error) when (error is COMException || error is InvalidOperationException) { }
        }

        private static T Read<T>(string payload) where T : class
        {
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload)))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
            }
            catch (SerializationException) { return null; }
        }

        [DataContract] private sealed class PageFrameTree
        {
            [DataMember(Name = "frameTree")] public FrameTree Tree { get; set; }
        }
        [DataContract] private sealed class FrameTree
        {
            [DataMember(Name = "frame")] public Frame Frame { get; set; }
        }
        [DataContract] private sealed class Frame
        {
            [DataMember(Name = "id")] public string Id { get; set; }
        }
        [DataContract] private sealed class DocumentRequest
        {
            [DataMember(Name = "type")] public string Type { get; set; }
            [DataMember(Name = "frameId")] public string FrameId { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
        [DataContract] private sealed class DocumentFailure
        {
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
            [DataMember(Name = "canceled")] public bool Canceled { get; set; }
            [DataMember(Name = "errorText")] public string ErrorText { get; set; }
        }
    }
}
