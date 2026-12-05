using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AnyMargin
{
    internal sealed class ProviderWelcome : Grid
    {
        private readonly Strings strings;
        private readonly bool dark;
        private readonly StackPanel group = new StackPanel { MaxWidth = 380 };
        private readonly Image logo = new Image { Stretch = Stretch.Uniform };
        private readonly TextBlock name = new TextBlock { TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold };
        private readonly TextBlock message = new TextBlock { TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
        private readonly TextBlock detail = new TextBlock { TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0), FontSize = 12 };
        private readonly Button action;
        private ChatProvider provider;
        private ChatState state;
        private bool offerNetworkLogin, waitingForExternalLogin;

        internal ProviderWelcome(Strings strings, bool dark, Brush background, Brush foreground, Brush muted,
            Action signIn, Action retry, Action openNetworkLogin = null, Action finishNetworkLogin = null)
        {
            this.strings = strings;
            this.dark = dark;
            Background = background;
            UseLayoutRounding = true;
            name.Foreground = foreground;
            message.Foreground = muted;
            detail.Foreground = muted;
            action = ActionButton(foreground, background);
            action.Click += (sender, args) =>
            {
                if (state == ChatState.AwaitingSignIn) signIn();
                else if (waitingForExternalLogin) finishNetworkLogin?.Invoke();
                else if (offerNetworkLogin) openNetworkLogin?.Invoke();
                else if (state == ChatState.NetworkError || state == ChatState.RuntimeError) retry();
            };
            group.Children.Add(logo);
            group.Children.Add(name);
            group.Children.Add(message);
            group.Children.Add(detail);
            group.Children.Add(action);
            Children.Add(new ScrollViewer
            {
                Content = group, VerticalAlignment = VerticalAlignment.Center, Focusable = false,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            });
            SizeChanged += (sender, args) => Fit();
        }

        internal void ShowProvider(ChatProvider selected, ChatState current, string networkMessage = null,
            string networkDetail = null, string proxyMode = "WebSystemProxy", bool canOpenNetworkLogin = false,
            bool externalLoginWaiting = false)
        {
            provider = selected;
            state = current;
            logo.Source = ProviderLogo.For(selected, dark);
            name.Text = selected.Name;
            bool signIn = current == ChatState.AwaitingSignIn;
            bool error = current == ChatState.NetworkError || current == ChatState.RuntimeError;
            offerNetworkLogin = error && canOpenNetworkLogin;
            waitingForExternalLogin = error && externalLoginWaiting;
            action.Content = strings[signIn ? "SignIn" : waitingForExternalLogin ? "NetworkLoginReturn" :
                offerNetworkLogin ? "NetworkLogin" : "Retry"];
            action.Visibility = signIn || error ? Visibility.Visible : Visibility.Collapsed;
            message.Visibility = signIn ? Visibility.Collapsed : Visibility.Visible;
            message.Text = signIn ? "" : strings[waitingForExternalLogin ? "NetworkLoginExternalWaiting" :
                current == ChatState.NetworkError ? (networkMessage ?? "WebNetwork") :
                current == ChatState.RuntimeError ? (networkMessage ?? "WebRuntime") : "WebLoading"];
            bool showDetail = error && !string.IsNullOrEmpty(networkDetail);
            detail.Visibility = showDetail ? Visibility.Visible : Visibility.Collapsed;
            detail.Text = showDetail ? strings[proxyMode] + " · " + networkDetail : "";
            Fit();
        }

        private void Fit()
        {
            if (provider == null) return;
            double width = ActualWidth, height = ActualHeight;
            double size = Math.Round(Math.Max(52, Math.Min(168, Math.Min(width * .33, height * .19))));
            double scale = (size - 52) / 116;
            // The whale is wide and the four-pointed star has less filled area than the round marks.
            logo.Width = Math.Round(size * (provider == ChatProvider.DeepSeek ? 1.30 : provider == ChatProvider.Gemini ? 1.10 : 1));
            logo.Height = Math.Round(logo.Width * logo.Source.Height / logo.Source.Width);
            logo.Margin = new Thickness(0, 0, 0, Math.Round(12 + 12 * scale));
            name.FontSize = Math.Round(22 + 14 * scale);
            action.Width = Math.Min(Math.Max(120, width - 64), Math.Round(164 + 64 * scale));
            action.MinHeight = Math.Round(38 + 12 * scale);
            action.FontSize = Math.Round(15 + 2 * scale);
            action.Margin = new Thickness(0, Math.Round(20 + 16 * scale), 0, 0);
            // Lift the group slightly above the midpoint, keeping short windows scrollable.
            group.Margin = new Thickness(20, 12, 20, 12 + Math.Round(Math.Max(0, height - 340) * .12));
        }

        private static Button ActionButton(Brush fill, Brush text)
        {
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            frame.SetValue(Border.PaddingProperty, new Thickness(14, 6, 14, 6));
            var label = new FrameworkElementFactory(typeof(ContentPresenter));
            label.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            label.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            frame.AppendChild(label);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
            foreach (var property in new[] { IsMouseOverProperty, Button.IsPressedProperty })
            {
                var trigger = new Trigger { Property = property, Value = true };
                trigger.Setters.Add(new Setter(OpacityProperty, property == IsMouseOverProperty ? .90 : .75));
                template.Triggers.Add(trigger);
            }
            return new Button
            {
                HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeights.SemiBold,
                Background = fill, Foreground = text, Template = template,
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }
    }
}
