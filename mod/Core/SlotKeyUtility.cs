using System;
using System.Security.Cryptography;
using System.Text;

namespace WobblyLifeDecrypted.Core
{
    /// <summary>
    /// Pure helper for deterministic, filesystem-safe Archipelago isolated save slot keys.
    /// </summary>
    public static class SlotKeyUtility
    {
        public static string ComputeSlotKey(string seedName, string slotName)
        {
            var sb = new StringBuilder();
            string cleanSlot = string.IsNullOrWhiteSpace(slotName) ? "player" : slotName.Trim().ToLowerInvariant();
            foreach (char c in cleanSlot)
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }

            string prefix = sb.ToString().Trim('_');
            if (string.IsNullOrEmpty(prefix))
            {
                prefix = "player";
            }
            if (prefix.Length > 32)
            {
                prefix = prefix.Substring(0, 32);
            }

            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(seedName ?? "default"));
            string shortHash = BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
            return $"{prefix}_{shortHash}";
        }
    }
}
