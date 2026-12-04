using System;
using System.Collections.Generic;
using System.Linq;

namespace AnyMargin
{
    internal sealed class ChatProvider
    {
        internal static readonly ChatProvider ChatGPT = new ChatProvider("chatgpt", "ChatGPT",
            "https://chatgpt.com/", "https://chatgpt.com/auth/login",
            "auth.openai.com", "auth0.openai.com", "setup.auth.openai.com", "chat.openai.com",
            "accounts.google.com", "login.microsoftonline.com", "login.live.com", "appleid.apple.com");
        internal static readonly ChatProvider DeepSeek = new ChatProvider("deepseek", "DeepSeek",
            "https://chat.deepseek.com/", "https://chat.deepseek.com/", "accounts.google.com");
        internal static readonly ChatProvider Claude = new ChatProvider("claude", "Claude",
            "https://claude.ai/", "https://claude.ai/login", "accounts.google.com");
        internal static readonly ChatProvider Gemini = new ChatProvider("gemini", "Gemini",
            "https://gemini.google.com/app", "https://gemini.google.com/app", "accounts.google.com");

        internal static IReadOnlyList<ChatProvider> All { get; } = Array.AsReadOnly(new[] { ChatGPT, DeepSeek, Claude, Gemini });
        internal static ChatProvider Default => ChatGPT;

        private readonly HashSet<string> signInHosts;
        internal string Id { get; }
        internal string Name { get; }
        internal string Address { get; }
        internal string LoginAddress { get; }
        internal string Host { get; }
        internal string Origin { get; }
        internal string ProfileName => this == ChatGPT ? null : Id;

        private ChatProvider(string id, string name, string address, string loginAddress, params string[] signInHosts)
        {
            Id = id;
            Name = name;
            Address = address;
            LoginAddress = loginAddress;
            var uri = new Uri(address);
            Host = uri.IdnHost;
            Origin = uri.GetLeftPart(UriPartial.Authority);
            this.signInHosts = new HashSet<string>(signInHosts, StringComparer.OrdinalIgnoreCase);
        }

        internal static ChatProvider Find(string id) => All.FirstOrDefault(provider =>
            string.Equals(id, provider.Id, StringComparison.OrdinalIgnoreCase)) ?? Default;

        internal bool AllowsNavigation(string value) => value == "about:blank" ||
            TryHttps(value, out var address) && (Host.Equals(address.IdnHost, StringComparison.OrdinalIgnoreCase) ||
                signInHosts.Contains(address.IdnHost));

        internal bool IsOfficialPage(string value)
        {
            if (!TryHttps(value, out var address) || !Host.Equals(address.IdnHost, StringComparison.OrdinalIgnoreCase)) return false;
            string path = Uri.UnescapeDataString(address.AbsolutePath);
            string firstSegment = path.TrimStart('/').Split('/')[0].ToLowerInvariant();
            switch (firstSegment)
            {
                case "auth":
                case "oauth":
                case "oauth2":
                case "login":
                case "logout":
                case "signin":
                case "sign-in":
                case "sign_in":
                case "signup":
                case "sign-up":
                case "sign_up":
                case "register":
                case "account":
                case "accounts":
                case "settings":
                case "profile":
                case "billing":
                case "sso":
                case "verify":
                    return false;
                default:
                    return true;
            }
        }

        private static bool TryHttps(string value, out Uri address) => Uri.TryCreate(value, UriKind.Absolute, out address) &&
            address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort && address.UserInfo.Length == 0;
    }
}
