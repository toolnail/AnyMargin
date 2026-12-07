using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AnyMargin
{
    internal sealed partial class MainWindow
    {
        private Button attachButton, fileButton, previewButton;
        private TextBlock fileName, attachLabel;
        private string selectedFile, displayedFile, previewText;
        private bool attaching;

        private FrameworkElement BuildDocumentBar()
        {
            var panel = new StackPanel { Margin = new Thickness(12, 10, 12, 6), UseLayoutRounding = true };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fileButton = Button("DocumentContext", ChooseNearbyFile);
            fileButton.Margin = new Thickness(0, 0, 8, 0);
            fileButton.MinHeight = 34;
            fileButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            fileName = SingleLine("", foreground);
            var title = new DockPanel();
            var file = DocumentIcon("M3,1.5 H9 L13,5.5 V14.5 H3 Z M9,1.5 V5.5 H13 M5.5,9 H10.5 M5.5,11.5 H9", muted);
            file.Margin = new Thickness(1, 0, 7, 0);
            title.Children.Add(file);
            var arrow = DocumentIcon("M4,6 L8,10 L12,6", muted);
            arrow.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(arrow, Dock.Right);
            title.Children.Add(arrow);
            title.Children.Add(fileName);
            fileButton.Content = title;

            attachButton = Button("AttachDocument", async () => await TransferDocument(false), true);
            attachButton.Margin = new Thickness(0);
            attachButton.MinHeight = 34;
            var action = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 2, 0) };
            var clip = DocumentIcon("M14,7.5 L8.4,13.1 A4,4 0 0 1 2.75,7.45 L8.15,2.05 A2.7,2.7 0 0 1 11.97,5.87 L6.6,11.24 A1.4,1.4 0 0 1 4.62,9.26 L9.45,4.43", accent);
            clip.Margin = new Thickness(0, 0, 6, 0);
            action.Children.Add(clip);
            attachLabel = SingleLine("", accent);
            action.Children.Add(attachLabel);
            attachButton.Content = action;
            Grid.SetColumn(attachButton, 1);
            row.Children.Add(fileButton);
            row.Children.Add(attachButton);
            panel.Children.Add(row);

            previewButton = Button("InsertPreview", async () => await InsertText(previewText));
            previewButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            previewButton.Margin = new Thickness(0, 6, 0, 0);
            panel.Children.Add(previewButton);
            ShowSelectionPreview(previewText);
            return panel;
        }

        private static System.Windows.Shapes.Path DocumentIcon(string geometry, Brush color) =>
            new System.Windows.Shapes.Path
            {
                Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(geometry), Stroke = color, StrokeThickness = 1.35,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };

        private static TextBlock SingleLine(string value, Brush color) =>
            new TextBlock { Text = value, Foreground = color, TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

        private void ShowSelectionPreview(string value)
        {
            previewText = string.IsNullOrWhiteSpace(value) ? null : value;
            if (previewButton == null) return;
            previewButton.Visibility = previewText == null ? Visibility.Collapsed : Visibility.Visible;
            previewButton.Content = SingleLine((previewText ?? "").Replace('\r', ' ').Replace('\n', ' '), muted);
            previewButton.ToolTip = strings["InsertPreview"];
        }

        private string DocumentPrompt => settings.DocumentPrompt ?? strings["DefaultDocumentPrompt"];

        private TextBox PromptField(Panel body)
        {
            var box = Field(body, "SettingsDocumentPrompt", DocumentPrompt);
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.Height = 88;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            return box;
        }

        private void SavePrompt(string value)
        {
            settings.DocumentPrompt = value.Trim() == strings["DefaultDocumentPrompt"] ? null : value.Trim();
        }

        private void RefreshDocumentBar()
        {
            if (fileButton == null || closing) return;
            var reader = docking?.Reader;
            string title = reader?.IsCurrent == true ? Native.Title(reader.Handle) : null;
            if (!ReferenceEquals(reader, contextFileReader) || title != contextFileTitle)
            {
                contextFileReader = reader;
                contextFileTitle = title;
                contextFile = title == null ? null : reader.DocumentPathForTitle(title) ?? DocumentFile.PathFromTitle(title);
                selectedFile = null;
                ShowSelectionPreview(null);
            }
            displayedFile = selectedFile ?? contextFile;
            string hint = DocumentFile.NameFromTitle(title);
            string name = displayedFile != null ? Path.GetFileName(displayedFile) :
                hint == null ? strings["ChooseLocalFile"] : hint + "  ·  " + strings["LocateFile"];
            fileName.Text = name;
            fileButton.ToolTip = (displayedFile ?? name) + "\n" + strings["NearbyFiles"];
            System.Windows.Automation.AutomationProperties.SetName(fileButton, name + " · " + strings["NearbyFiles"]);
            attachLabel.Text = string.Format(strings["AttachDocument"], chat.Provider.Name);
            System.Windows.Automation.AutomationProperties.SetName(attachButton, attachLabel.Text);
            System.Windows.Automation.AutomationProperties.SetHelpText(attachButton, strings["AttachNotice"]);
            attachButton.ToolTip = attachLabel.Text + "\n" + strings["AttachNotice"] +
                (DocumentPrompt.Length == 0 ? "" : "\n\n" + DocumentPrompt);
            attachButton.IsEnabled = fileButton.IsEnabled = !attaching;
            attachButton.Opacity = attaching ? .6 : 1;
        }

        private void SelectFile(string path)
        {
            if (contextFile == null) contextFile = path;
            selectedFile = path;
            RefreshDocumentBar();
            ShowStatus("Ready");
        }

        private async void ChooseNearbyFile()
        {
            RefreshDocumentBar();
            string original = displayedFile;
            if (original == null)
            {
                string chosen = ChooseContextFile(DialogOwner);
                if (chosen != null) SelectFile(chosen);
                return;
            }

            var dialog = Dialog("NearbyFiles", 470, 440);
            var body = new DockPanel { Margin = new Thickness(16) };
            var folder = SingleLine(Path.GetDirectoryName(original), muted);
            folder.ToolTip = folder.Text;
            DockPanel.SetDock(folder, Dock.Top);
            body.Children.Add(folder);
            var filter = Field(body, "FilterFiles", "");
            DockPanel.SetDock(body.Children[1], Dock.Top);
            DockPanel.SetDock(filter, Dock.Top);
            var actions = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
            DockPanel.SetDock(actions, Dock.Bottom);
            body.Children.Add(actions);
            var list = new ListBox { Background = raised, Foreground = foreground, BorderBrush = border,
                Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(list, strings["NearbyFiles"]);
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            body.Children.Add(list);
            string choice = original;
            bool asText = false;
            var choose = Button("SelectFile", () => dialog.DialogResult = true, true);
            choose.IsDefault = true;
            var text = Button("InsertDocumentText", () => { asText = true; dialog.DialogResult = true; });
            actions.Children.Add(choose);
            actions.Children.Add(text);
            actions.Children.Add(Button("ChooseDocumentFile", () =>
            {
                var picked = ChooseContextFile(dialog);
                if (picked != null) { choice = picked; dialog.DialogResult = true; }
            }));
            var cancel = Button("Cancel", dialog.Close);
            cancel.IsCancel = true;
            actions.Children.Add(cancel);
            list.SelectionChanged += (s, e) =>
            {
                choice = (list.SelectedItem as ListBoxItem)?.Tag as string;
                choose.IsEnabled = choice != null;
                text.IsEnabled = choice != null && DocumentText.Supports(choice);
                text.Opacity = text.IsEnabled ? 1 : .5;
            };
            list.MouseDoubleClick += (s, e) => { if (choice != null) dialog.DialogResult = true; };
            string[] paths = { original };
            string current = contextFile;
            void Populate()
            {
                string keep = choice ?? original;
                list.Items.Clear();
                foreach (string path in paths.Where(p => Path.GetFileName(p).IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).Take(200))
                {
                    string label = Path.GetFileName(path);
                    if (string.Equals(path, current, StringComparison.OrdinalIgnoreCase)) label += "    ·  " + strings["PrimaryFile"];
                    var item = new ListBoxItem { Content = label, Tag = path, ToolTip = path, Padding = new Thickness(7, 5, 7, 5) };
                    list.Items.Add(item);
                    if (string.Equals(keep, path, StringComparison.OrdinalIgnoreCase)) list.SelectedItem = item;
                }
                if (list.SelectedItem == null && list.Items.Count > 0) list.SelectedIndex = 0;
                if (list.Items.Count == 0) choose.IsEnabled = text.IsEnabled = false;
            }
            filter.TextChanged += (s, e) => Populate();
            Populate();
            dialog.Content = body;
            dialog.Loaded += async (s, e) =>
            {
                filter.Focus();
                paths = await Task.Run(() => DocumentFile.Nearby(original, current));
                if (dialog.IsVisible) Populate();
            };
            if (dialog.ShowDialog() != true || closing || choice == null) return;
            RefreshDocumentBar();
            if (original != displayedFile) { ShowStatus("DocumentChanged"); return; }
            SelectFile(choice);
            if (asText) await TransferDocument(true);
        }

        private async Task TransferDocument(bool asText)
        {
            if (closing || inserting || writing || attaching) return;
            string shown = displayedFile;
            RefreshDocumentBar();
            if (shown != displayedFile) { ShowStatus("DocumentChanged"); return; }
            if (displayedFile == null)
            {
                var choice = ChooseContextFile(DialogOwner);
                if (choice == null) return;
                SelectFile(choice);
            }
            string path = ChatAttachment.LocalDocument(displayedFile);
            if (path == null) { ShowStatus("DocumentFileNotSupported"); return; }
            var target = chat.CurrentTarget();
            if (!target()) { ShowStatus("ComposerNotReady"); return; }
            var provider = chat.Provider;
            string prompt = DocumentPrompt;
            attaching = true;
            RefreshDocumentBar();
            try
            {
                if (asText)
                {
                    ShowStatus("ReadingDocument");
                    var document = await Task.Run(() => DocumentText.Read(path));
                    if (closing) return;
                    if (!target() || path != displayedFile) { ShowStatus("DocumentChanged"); return; }
                    if (string.IsNullOrWhiteSpace(document?.Content)) { ShowStatus("DocumentTextUnavailable"); return; }
                    string heading = string.Format(strings[document.Truncated ? "DocumentExcerptHeading" : "DocumentTextHeading"], Path.GetFileName(path));
                    await InsertText((prompt.Length == 0 ? "" : prompt + "\n\n") + heading + "\n\n" + document.Content, false, target);
                    if (diagnostic == "InsertedIntoChat" && document.Truncated) ShowStatus("DocumentExcerptInserted");
                    return;
                }

                ShowStatus("AttachingDocument");
                bool offered = await chat.AttachDocument(path);
                if (closing) return;
                if (!target()) { ShowStatus("AttachmentPageChanged"); return; }
                if (!offered) { ShowStatus("AttachmentUnavailable"); return; }
                if (prompt.Length == 0) { ShowStatus("AttachmentGivenToSite"); return; }
                await InsertText(prompt, false, target);
                if (closing) return;
                if (diagnostic == "InsertedIntoChat") ShowStatus("AttachmentPrepared");
                else if (pendingProvider == provider && pendingText == prompt) ShowStatus("AttachmentPromptPending");
                else ShowStatus("AttachmentCheck");
            }
            finally { attaching = false; RefreshDocumentBar(); }
        }
    }
}
