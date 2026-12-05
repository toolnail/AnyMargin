using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace AnyMargin
{
    internal static class BrowserProxy
    {
        private static readonly Regex Endpoint = new Regex(
            @"\A(?:(?<scheme>https?|socks5)://)?(?<host>\[[a-f0-9:.]+\]|[a-z0-9.-]+):(?<port>[0-9]{1,5})/?\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool TryNormalize(string input, out string address)
        {
            address = null;
            if (string.IsNullOrWhiteSpace(input)) return true;
            var match = Endpoint.Match(input.Trim());
            if (!match.Success ||
                !int.TryParse(match.Groups["port"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) ||
                port < 1 || port > 65535) return false;

            string scheme = match.Groups["scheme"].Success ? match.Groups["scheme"].Value.ToLowerInvariant() : "http";
            string host = match.Groups["host"].Value;
            if (!Uri.TryCreate(scheme + "://" + host + ":" + port.ToString(CultureInfo.InvariantCulture), UriKind.Absolute, out var uri) ||
                (uri.HostNameType != UriHostNameType.Dns && uri.HostNameType != UriHostNameType.IPv4 &&
                 uri.HostNameType != UriHostNameType.IPv6)) return false;
            string normalizedHost = uri.HostNameType == UriHostNameType.IPv6 ? host.ToLowerInvariant() : uri.Host;
            address = scheme + "://" + normalizedHost + ":" + port.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        internal static bool TryNormalizePac(string input, out string address)
        {
            address = null;
            if (string.IsNullOrWhiteSpace(input)) return true;
            string value = input.Trim();
            foreach (char character in value)
            {
                if (char.IsWhiteSpace(character) || char.IsControl(character) || character == '"' || character == '\\')
                    return false;
            }
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || uri.Port < 1)
                return false;
            address = uri.AbsoluteUri;
            return true;
        }

        internal static CoreWebView2EnvironmentOptions CreateOptions(string fixedSetting, string pacSetting = null)
        {
            if (!TryNormalize(fixedSetting, out string server) || !TryNormalizePac(pacSetting, out string pac) ||
                (server != null && pac != null))
                throw new InvalidOperationException("The proxy settings are invalid.");
            if (server == null && pac == null) return null;
            return new CoreWebView2EnvironmentOptions { AdditionalBrowserArguments =
                server != null ? "--proxy-server=" + server : "--proxy-pac-url=" + pac };
        }
    }
}
