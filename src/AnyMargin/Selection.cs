using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Threading;

namespace AnyMargin
{
    internal enum SelectionKind { Text, Empty, NoProvider, Unavailable, OutOfScope }

    internal sealed class SelectionResult
    {
        internal SelectionKind Kind { get; }
        internal string Text { get; }
        internal SelectionResult(SelectionKind kind, string text = null) { Kind = kind; Text = text; }
    }

    internal sealed class Selection : IDisposable
    {
        internal const int MaxText = 10000;
        private readonly Dispatcher ui;
        private readonly Dispatcher worker;
        private readonly AutomationEventHandler selectionChanged;
        private AutomationElement subscription;
        private ReaderWindow subscribedReader;
        private ReaderWindow requestedReader;
        private int subscriptionQueued;
        private Task<SelectionResult> pending;
        private bool disposed;

        internal event Action Changed;

        internal Selection(Dispatcher ui)
        {
            this.ui = ui;
            var started = new TaskCompletionSource<Dispatcher>();
            var thread = new Thread(() =>
            {
                started.SetResult(Dispatcher.CurrentDispatcher);
                Dispatcher.Run();
            }) { Name = "Reader UI Automation", IsBackground = true };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            worker = started.Task.GetAwaiter().GetResult();
            selectionChanged = (sender, args) =>
            {
                // Coalesce event bursts before handing them to the UI debounce timer.
                if (Interlocked.Exchange(ref eventQueued, 1) != 0) return;
                ui.BeginInvoke(new Action(() =>
                {
                    Interlocked.Exchange(ref eventQueued, 0);
                    if (!disposed) Changed?.Invoke();
                }));
            };
        }

        private int eventQueued;

        internal void Observe(ReaderWindow reader)
        {
            if (ReferenceEquals(Interlocked.Exchange(ref requestedReader, reader), reader)) return;
            ScheduleObservation();
        }

        private void ScheduleObservation()
        {
            if (Interlocked.Exchange(ref subscriptionQueued, 1) != 0) return;
            worker.BeginInvoke(new Action(() =>
            {
                var reader = Volatile.Read(ref requestedReader);
                try
                {
                    if (ReferenceEquals(subscribedReader, reader)) return;
                    RemoveSubscription();
                    if (reader == null || !reader.IsForeground) return;
                    var root = AutomationElement.FromHandle(reader.Handle);
                    Automation.AddAutomationEventHandler(TextPattern.TextSelectionChangedEvent, root,
                        TreeScope.Subtree, selectionChanged);
                    subscription = root;
                    subscribedReader = reader;
                }
                catch (Exception error) when (ProviderError(error)) { }
                finally
                {
                    Interlocked.Exchange(ref subscriptionQueued, 0);
                    if (!ReferenceEquals(reader, Volatile.Read(ref requestedReader))) ScheduleObservation();
                }
            }));
        }

        internal async Task<SelectionResult> Get(ReaderWindow reader, bool manual)
        {
            if (pending != null && !pending.IsCompleted) return new SelectionResult(SelectionKind.Unavailable);
            pending = worker.InvokeAsync(() => Read(reader, manual)).Task;
            var completed = await Task.WhenAny(pending, Task.Delay(900));
            return completed == pending ? await pending : new SelectionResult(SelectionKind.Unavailable);
        }

        private static SelectionResult Read(ReaderWindow reader, bool manual)
        {
            try
            {
                if (!reader.IsForeground) return new SelectionResult(SelectionKind.Unavailable);
                var root = AutomationElement.FromHandle(reader.Handle);
                var focused = AutomationElement.FocusedElement;
                var chain = new List<AutomationElement>();
                bool inside = false;
                for (int depth = 0; focused != null && depth < 30; depth++)
                {
                    if (focused.Equals(root)) { inside = true; break; }
                    int hwnd = focused.Current.NativeWindowHandle;
                    if (hwnd != 0)
                    {
                        if (Native.GetAncestor(new IntPtr(hwnd), 2) == reader.Handle) inside = true;
                        else if (inside) break;
                    }
                    // A nested native HWND can establish ownership, but its ancestors may
                    // still provide the document's TextPattern.
                    chain.Add(focused);
                    focused = TreeWalker.RawViewWalker.GetParent(focused);
                }
                if (!reader.IsForeground || root.Current.IsPassword || chain.Exists(item => item.Current.IsPassword))
                    return new SelectionResult(SelectionKind.OutOfScope);
                if (!inside)
                    return new SelectionResult(manual && ClipboardTransfer.CanCopyFrom(reader)
                        ? SelectionKind.Unavailable : SelectionKind.OutOfScope);
                // Avoid reading a browser address, search field, or editable PDF form automatically.
                if (!manual && chain.Exists(item => item.Current.ControlType == ControlType.Edit))
                    return new SelectionResult(SelectionKind.OutOfScope);

                bool found = false;
                foreach (var element in chain.Concat(new[] { root }))
                {
                    if (!reader.IsForeground) return new SelectionResult(SelectionKind.Unavailable);
                    var text = ReadRanges(element, ref found);
                    if (text != null) return new SelectionResult(SelectionKind.Text, text);
                }
                if (!found)
                {
                    // Some readers keep keyboard focus on a hosting pane. Only query an unambiguous
                    // document within that pane; several documents may include inactive browser tabs.
                    var pane = chain.LastOrDefault() ?? root;
                    var documents = pane.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                    if (documents.Count == 1 && reader.IsForeground)
                    {
                        var text = ReadRanges(documents[0], ref found);
                        if (text != null) return new SelectionResult(SelectionKind.Text, text);
                    }
                }
                return new SelectionResult(found ? SelectionKind.Empty : SelectionKind.NoProvider);
            }
            catch (Exception error) when (ProviderError(error)) { return new SelectionResult(SelectionKind.Unavailable); }
        }

        private static string ReadRanges(AutomationElement element, ref bool found)
        {
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object data)) return null;
            var pattern = (TextPattern)data;
            if (pattern.SupportedTextSelection == SupportedTextSelection.None) return null;
            var selection = pattern.GetSelection();
            found = true;
            int remaining = Selection.MaxText;
            var parts = new List<string>();
            foreach (var range in selection ?? Array.Empty<System.Windows.Automation.Text.TextPatternRange>())
            {
                if (remaining <= 0) break;
                string value = range.GetText(remaining)?.Trim();
                if (string.IsNullOrEmpty(value)) continue;
                parts.Add(value);
                remaining -= value.Length + 1;
            }
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        private void RemoveSubscription()
        {
            if (subscription == null) return;
            try { Automation.RemoveAutomationEventHandler(TextPattern.TextSelectionChangedEvent, subscription, selectionChanged); }
            finally { subscription = null; subscribedReader = null; }
        }

        private static bool ProviderError(Exception error) =>
            error is ElementNotAvailableException || error is InvalidOperationException || error is COMException ||
            error is UnauthorizedAccessException || error is NotSupportedException || error is ArgumentException;

        public void Dispose()
        {
            disposed = true;
            Volatile.Write(ref requestedReader, null);
            worker.BeginInvoke(new Action(() =>
            {
                try { RemoveSubscription(); }
                catch (Exception error) when (ProviderError(error)) { }
                Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
            }));
        }
    }
}
