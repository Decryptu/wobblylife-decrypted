using System;

namespace WobblyLifeDecrypted.Core
{
    /// <summary>
    /// Pure formatting, sanitization, and URI parsing helpers for Archipelago notifications and connection UX.
    /// Kept dependency-free so unit tests can exercise it directly.
    /// </summary>
    public static class ApMessageFormatter
    {
        public static string SanitizeRichText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return text.Replace("<", "\u2039").Replace(">", "\u203a");
        }

        public static string FormatReceivedToast(string itemName, string senderName, int senderSlot, int ownSlot)
        {
            string safeItem = SanitizeRichText(string.IsNullOrWhiteSpace(itemName) ? "an item" : itemName.Trim());
            if (ownSlot > 0 && senderSlot == ownSlot)
            {
                return $"Found {safeItem}!";
            }
            if (senderSlot <= 0 || string.IsNullOrWhiteSpace(senderName))
            {
                return $"Received {safeItem} (Server)";
            }
            return $"Received {safeItem} from {SanitizeRichText(senderName.Trim())}";
        }

        public static string FormatSentToast(string itemName, string receiverName)
        {
            string safeItem = SanitizeRichText(string.IsNullOrWhiteSpace(itemName) ? "an item" : itemName.Trim());
            string safeReceiver = SanitizeRichText(string.IsNullOrWhiteSpace(receiverName) ? "another player" : receiverName.Trim());
            return $"Sent {safeItem} to {safeReceiver}!";
        }

        public static string FormatHintToast(
            string itemName,
            string locationName,
            string finderName,
            string receiverName,
            bool isReceiverMe,
            bool isFinderMe)
        {
            string item = SanitizeRichText(string.IsNullOrWhiteSpace(itemName) ? "an item" : itemName.Trim());
            string loc = SanitizeRichText(string.IsNullOrWhiteSpace(locationName) ? "a location" : locationName.Trim());
            string finder = SanitizeRichText(string.IsNullOrWhiteSpace(finderName) ? "a player" : finderName.Trim());
            string receiver = SanitizeRichText(string.IsNullOrWhiteSpace(receiverName) ? "a player" : receiverName.Trim());

            if (isReceiverMe && isFinderMe)
            {
                return $"Hint: Your {item} is at {loc}";
            }
            if (isReceiverMe)
            {
                return $"Hint: Your {item} is at {loc} ({finder}'s world)";
            }
            if (isFinderMe)
            {
                return $"Hint: {receiver}'s {item} is at your {loc}";
            }
            return $"Hint: {receiver}'s {item} is at {loc} ({finder})";
        }

        public static float ComputeToastDuration(string text)
        {
            int len = string.IsNullOrEmpty(text) ? 0 : text.Length;
            float seconds = 4.2f + len * 0.032f;
            if (seconds < 4.5f) return 4.5f;
            if (seconds > 8.5f) return 8.5f;
            return seconds;
        }

        /// <summary>
        /// Parses `archipelago://slot:pass@host:port`, `wss://host:port`, `ws://host:port`, or `host:port`.
        /// Returns true if the input contained structured components that should populate the form.
        /// </summary>
        public static bool TryParseConnectionString(
            string raw,
            out string host,
            out int port,
            out string slot,
            out string password)
        {
            host = "";
            port = 38281;
            slot = "";
            password = "";

            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("/connect ", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring("/connect ".Length).Trim();
            }

            bool hasScheme = trimmed.IndexOf("://", StringComparison.Ordinal) >= 0;
            bool hasColonPort = !hasScheme && trimmed.Contains(":") && !trimmed.Contains(" ");
            if (!hasScheme && !hasColonPort)
            {
                return false;
            }

            string candidate = hasScheme ? trimmed : ("archipelago://" + trimmed);
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            {
                return false;
            }

            host = uri.Host;
            port = uri.Port > 0 ? uri.Port : 38281;

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                int sep = uri.UserInfo.IndexOf(':');
                if (sep >= 0)
                {
                    slot = Uri.UnescapeDataString(uri.UserInfo.Substring(0, sep));
                    password = Uri.UnescapeDataString(uri.UserInfo.Substring(sep + 1));
                }
                else
                {
                    slot = Uri.UnescapeDataString(uri.UserInfo);
                }
            }

            return true;
        }
    }
}
