using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace AnyMargin
{
    // Called only by the disposable, locally mapped WebView smoke fixture.
    internal static class ChatAttachmentSmoke
    {
        internal static async Task<bool> VerifyFallback(CoreWebView2 browser, string path)
        {
            await browser.ExecuteScriptAsync(@"(() => {
                const input = document.querySelector('input[type=file]');
                input.value = '';
                input.disabled = true;
                window.dropCount = 0;
                window.acceptDrop = false;
                const editor = document.querySelector('[data-fixture-composer]');
                editor.addEventListener('drop', async event => {
                    if (!window.acceptDrop) return;
                    event.preventDefault();
                    window.dropCount++;
                    const files = event.dataTransfer.files;
                    if (files.length !== 1) return;
                    window.dropName = files[0].name;
                    window.dropContent = await files[0].text();
                });
            })()");
            if (await ChatAttachment.Attach(browser, path, () => true))
                return Fail("disabled upload control accepted a file");

            // Only a decoy in a different form remains. An unhandled drop must fail cleanly.
            await browser.ExecuteScriptAsync(@"(() => {
                const input = document.querySelector('input[type=file]');
                input.disabled = false;
                const unrelated = document.createElement('form');
                document.body.append(unrelated);
                unrelated.append(input);
            })()");
            if (await ChatAttachment.Attach(browser, path, () => true))
                return Fail("unhandled drop reported success");

            await browser.ExecuteScriptAsync("window.acceptDrop = true");
            int checks = 0;
            if (await ChatAttachment.Attach(browser, path, () => ++checks < 3))
                return Fail("stale destination accepted a file");
            if (!await ChatAttachment.Attach(browser, path, () => true))
                return Fail("composer drop was not acknowledged");
            const string verify = @"window.dropCount === 1 && window.dropName === 'fixture-document.txt' &&
                window.dropContent === 'Synthetic document attachment' && !window.sent &&
                document.querySelectorAll('input[type=file]').length === 1 &&
                !document.querySelector('input[type=file]').files.length";
            for (int tick = 0; tick < 20; tick++)
            {
                if (await browser.ExecuteScriptAsync(verify) == "true") return true;
                await Task.Delay(50);
            }
            return Fail("unexpected drop count, content, or recipient");
        }

        private static bool Fail(string reason)
        {
            Console.Error.WriteLine("WebView2 attachment smoke: " + reason);
            return false;
        }
    }
}
