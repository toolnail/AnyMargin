using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace AnyMargin
{
    internal static class ChatComposer
    {
        internal static bool IsOfficialPage(string url) =>
            ChatProvider.ChatGPT.IsOfficialPage(url);

        // A caller declares the provider ID before calling findEditor in its origin-guarded scope.
        internal const string EditorLookup = @"
                const fields = 'textarea, [contenteditable=""""], [contenteditable=""true""], [contenteditable=""plaintext-only""]';
                const visible = element => (element instanceof HTMLTextAreaElement || element.isContentEditable)
                    && !element.matches(':disabled') && !element.readOnly
                    && !element.closest('[hidden], [inert], [aria-hidden=""true""], [aria-disabled=""true""], [aria-readonly=""true""]')
                    && [...element.getClientRects()].some(rect => rect.width > 1 && rect.height > 1)
                    && (typeof element.checkVisibility !== 'function'
                        ? getComputedStyle(element).visibility === 'visible'
                        : element.checkVisibility({ visibilityProperty: true, opacityProperty: true }));
                const findFields = (markers, matches = fields) => {
                    const candidates = new Set();
                    for (const marker of document.querySelectorAll(markers)) {
                        if (marker.matches(matches)) {
                            if (visible(marker)) candidates.add(marker);
                            continue;
                        }
                        for (const field of marker.querySelectorAll(matches)) if (visible(field)) candidates.add(field);
                    }
                    return candidates;
                };
                // On narrow layouts a provider may replace its normal editor ID with an
                // accessible name. Match only its own prompt names, including placeholder
                // attributes on an empty ProseMirror paragraph. Never guess from position.
                const namedFields = names => {
                    const wanted = new Set(names.map(name => name.toLowerCase()));
                    const matches = field => {
                        const label = (field.getAttribute('aria-labelledby') || '').trim().split(/\s+/)
                            .map(id => document.getElementById(id)?.textContent || '').join(' ');
                        return [field.getAttribute('aria-label'), field.getAttribute('aria-placeholder'),
                            field.getAttribute('placeholder'), field.getAttribute('data-placeholder'), label,
                            field.querySelector(':scope > p[data-placeholder]')?.getAttribute('data-placeholder')]
                            .some(name => name && wanted.has(name.replace(/\s+/g, ' ').trim().toLowerCase()));
                    };
                    return new Set([...document.querySelectorAll(fields)].filter(field =>
                        !field.closest('aside, nav, [role=search], [role=dialog], dialog') && visible(field) && matches(field)));
                };
                const findEditor = provider => {
                    let candidates;
                    switch (provider) {
                        case 'chatgpt':
                            candidates = findFields('#prompt-textarea');
                            if (!candidates.size) candidates = namedFields(['询问 ChatGPT', '向 ChatGPT 提问',
                                '问问 ChatGPT', 'Ask ChatGPT', 'Message ChatGPT', 'Ask anything', '询问任何问题']);
                            if (!candidates.size) candidates = findFields(
                                'form[data-type=""unified-composer""], [data-testid=""composer""], #composer-background, main form textarea[name=""prompt""]');
                            break;
                        case 'deepseek':
                            candidates = findFields('textarea#chat-input, textarea[data-testid=""chat-input""], main form textarea[name=""message""]');
                            if (!candidates.size) candidates = namedFields(['给 DeepSeek 发送消息', '给 DeepSeek 发消息', 'Message DeepSeek']);
                            break;
                        case 'claude':
                            candidates = findFields('[data-testid=""chat-input""], [data-testid=""chat-input-container""]');
                            if (!candidates.size) candidates = findFields('main .tiptap.ProseMirror[contenteditable=""true""]');
                            if (!candidates.size) candidates = namedFields(['Write your prompt to Claude', 'Message Claude', 'Talk to Claude', '给 Claude 发消息']);
                            break;
                        case 'gemini': {
                            candidates = namedFields(['为 Gemini 输入提示', '问问 Gemini', '输入 Gemini 提示',
                                'Enter a prompt for Gemini', 'Enter a prompt here', 'Ask Gemini']);
                            if (!candidates.size) candidates = findFields('rich-textarea, bard-text-input');
                            break;
                        }
                        default: return null;
                    }
                    return candidates.size === 1 ? candidates.values().next().value : null;
                };";

        internal static string PrepareNativeScript(ChatProvider provider, string page, string text, string operation)
        {
            // Keep the draft and selection inside the exact page. The host receives only a result code.
            return @"((provider, origin, page, text, operation) => {
                const samePage = () => location.origin === origin && location.href === page;
                if (!samePage()) return 'page_changed';" + EditorLookup + @"
                const read = element => element instanceof HTMLTextAreaElement ? element.value : element.innerText;
                const normalize = value => value.replace(/[\u200B\uFEFF]/g, '').replace(/\s+/g, ' ').trim();
                const endOf = editor => {
                    let node = editor;
                    while (node.lastChild) {
                        const child = node.lastChild;
                        if (child.nodeType === Node.TEXT_NODE) {
                            node = child;
                            break;
                        }
                        if (!(child instanceof HTMLElement) || !child.isContentEditable || child.matches('br, img, hr')) break;
                        node = child;
                    }
                    const end = document.createRange();
                    const length = node.nodeType === Node.TEXT_NODE ? node.length : node.childNodes.length;
                    // An empty paragraph often ends in a placeholder break. Put the caret inside it.
                    end.setStart(node, node.lastChild?.nodeName === 'BR' ? length - 1 : length);
                    end.collapse(true);
                    return end;
                };

                const initial = findEditor(provider);
                if (!initial || !normalize(text)) return 'missing';
                // A placeholder-based accessible name can disappear on focus or first input.
                // Keep the exact connected node we identified, never a different unnamed field.
                const currentEditor = () => initial.isConnected && visible(initial) ? initial : findEditor(provider);
                initial.focus();
                const editor = currentEditor();
                if (!samePage()) return 'page_changed';
                if (!editor || document.activeElement !== editor) return 'focus';
                const area = editor instanceof HTMLTextAreaElement;
                const before = read(editor);
                const beforeText = editor.textContent;
                const hasDraft = area ? before.length > 0 : beforeText.length > 0
                    || editor.querySelector('img, [contenteditable=""false""]') !== null;
                const insertion = (hasDraft ? '\n\n' : '') + text;
                if (area && editor.maxLength >= 0 && before.length + insertion.length > editor.maxLength) return 'rejected';

                let selection, end;
                if (area) {
                    editor.setSelectionRange(before.length, before.length);
                } else {
                    selection = window.getSelection();
                    if (!selection) return 'focus';
                    end = endOf(editor);
                    selection.removeAllRanges();
                    selection.addRange(end.cloneRange());
                }

                const caretAtEnd = () => {
                    if (area) return editor.selectionStart === before.length && editor.selectionEnd === before.length;
                    if (!selection.rangeCount || !selection.isCollapsed || !editor.contains(selection.anchorNode)) return false;
                    // Empty paragraphs, inline wrappers and trailing placeholder breaks may
                    // normalize to several different DOM positions for the same visual caret.
                    const tail = selection.getRangeAt(0).cloneRange();
                    tail.setEnd(editor, editor.childNodes.length);
                    if (tail.toString().replace(/[\u200B\uFEFF]/g, '').length) return false;
                    return !tail.cloneContents().querySelector('img, hr, [contenteditable=""false""]');
                };
                // Editors rewrite decorations, CSS classes and placeholder markup on focus.
                const changed = () => !editor.isConnected || read(editor) !== before || (!area && editor.textContent !== beforeText);
                const readyToEdit = () => samePage() && document.activeElement === editor &&
                    currentEditor() === editor && !changed() && caretAtEnd();
                const previous = normalize(before);
                const expected = normalize(text);
                let inputObserved = false;
                const verify = () => {
                    if (!samePage()) return 'uncertain';
                    const current = currentEditor();
                    if (!current) return 'uncertain';
                    const after = normalize(read(current));
                    if (after.startsWith(previous) && normalize(after.slice(previous.length)) === expected) return 'inserted';
                    return inputObserved || current !== editor || changed() ? 'uncertain' : 'unchanged';
                };
                if (!samePage()) return 'page_changed';
                if (!readyToEdit()) return 'focus';

                const guard = event => {
                    if (event.isTrusted && typeof event.data === 'string' && normalize(event.data) === expected &&
                        (event.target !== editor || !readyToEdit())) event.preventDefault();
                };
                const observeInput = event => {
                    if (event.isTrusted && event.target === editor) inputObserved = true;
                };
                // Some rich editors deliberately ignore browser insertText but handle
                // plain-text paste through their own document model. Supply a private
                // DataTransfer only after an unchanged draft and no input event.
                let attemptedPaste = false;
                const paste = () => {
                    if (attemptedPaste || verify() !== 'unchanged' || !readyToEdit()) return 'uncertain';
                    attemptedPaste = true;
                    const data = new DataTransfer();
                    data.setData('text/plain', insertion);
                    const event = new ClipboardEvent('paste', { bubbles: true, cancelable: true, composed: true, clipboardData: data });
                    editor.dispatchEvent(event);
                    return verify();
                };
                Object.defineProperty(window, operation, { configurable: true, value: {
                    readyToEdit, verify, paste, cleanup: () => {
                        document.removeEventListener('beforeinput', guard, true);
                        document.removeEventListener('input', observeInput, true);
                        delete window[operation];
                    }
                }});
                document.addEventListener('beforeinput', guard, true);
                document.addEventListener('input', observeInput, true);
                return hasDraft ? 'ready_with_draft' : 'ready';
            })(" + Json(provider.Id) + "," + Json(provider.Origin) + "," + Json(page) + "," + Json(text) + "," + Json(operation) + ")";
        }

        internal static string NativeStateScript(ChatProvider provider, string page, string operation, string action) =>
            @"((origin, page, operation, action) => {
                if (location.origin !== origin) return 'page_changed';
                const state = window[operation];
                if (action === 'cleanup') { state?.cleanup(); return null; }
                if (location.href !== page) return 'page_changed';
                if (!state) return 'unavailable';
                if (action === 'paste') return state.paste();
                return action === 'verify' ? state.verify() : state.readyToEdit() ? 'ready' : 'focus';
            })(" + Json(provider.Origin) + "," + Json(page) + "," + Json(operation) + "," + Json(action) + ")";

        internal static string NativeTextParameters(string text) => "{\"text\":" + Json(text) + "}";

        internal static string VerifyFixtureScript(string expectedAppend) =>
            @"(expected => {
                const input = document.querySelector('[data-fixture-composer]');
                const draft = input instanceof HTMLTextAreaElement ? input.value : input.innerText;
                return (expected ? draft.startsWith('Existing draft') && draft.includes(expected)
                    && draft.indexOf(expected) === draft.lastIndexOf(expected) : draft === 'Existing draft')
                    && input.querySelector('span') === null
                    && document.getElementById('untouched').value === 'outside'
                    && !document.querySelector('[data-fixture-decoy]')?.textContent && !window.sent;
            })(" + Json(expectedAppend) + ")";

        private static string Json(string value)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(string)).WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }
}
