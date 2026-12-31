#nullable enable
using System;
using System.Globalization;

namespace YARG.Updates
{
    /// <summary>
    /// Pure C# Semantic Versioning 2.0.0 value type (MAJOR.MINOR.PATCH with optional pre-release).
    /// Zero UnityEngine dependency so both runtime code and standalone validation harnesses share it directly.
    /// </summary>
    public readonly struct SemVer : IComparable<SemVer>, IEquatable<SemVer>
    {
        public const string DefaultFallbackVersionString = "0.7.0";
        public static readonly SemVer DefaultFallback = new SemVer(0, 7, 0, null);

        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }
        public string? PreRelease { get; }

        public bool IsPreRelease => !string.IsNullOrEmpty(PreRelease);

        public SemVer(int major, int minor, int patch, string? preRelease = null)
        {
            if (major < 0) throw new ArgumentOutOfRangeException(nameof(major));
            if (minor < 0) throw new ArgumentOutOfRangeException(nameof(minor));
            if (patch < 0) throw new ArgumentOutOfRangeException(nameof(patch));

            Major = major;
            Minor = minor;
            Patch = patch;
            PreRelease = string.IsNullOrWhiteSpace(preRelease) ? null : preRelease!.Trim();
        }

        public static SemVer Parse(string raw, bool allowLeadingV = true)
        {
            if (allowLeadingV)
            {
                if (TryParse(raw, out SemVer parsed))
                {
                    return parsed;
                }
            }
            else
            {
                if (TryParseStrict(raw, out SemVer parsed))
                {
                    return parsed;
                }
            }

            throw new FormatException($"Invalid semantic version: '{raw}'");
        }

        public static bool TryParse(string? raw, out SemVer version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string clean = raw!.Trim().TrimStart('\uFEFF');
            if (clean.Length > 1 && (clean[0] == 'v' || clean[0] == 'V') && char.IsDigit(clean[1]))
            {
                clean = clean.Substring(1);
            }

            // Strip build metadata (+...) if present in display strings before strict core parse
            int plusIdx = clean.IndexOf('+');
            if (plusIdx > 0)
            {
                string buildMeta = clean.Substring(plusIdx + 1);
                if (!IsValidDotIdentifiers(buildMeta, disallowLeadingZerosOnNumeric: false))
                {
                    return false;
                }
                clean = clean.Substring(0, plusIdx);
            }
            else if (plusIdx == 0)
            {
                return false;
            }

            return TryParseStrict(clean, out version);
        }

        /// <summary>
        /// Strict Schema v1 SemVer parser matching ^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?$
        /// with SemVer 2.0.0 numeric leading-zero rejection.
        /// </summary>
        public static bool TryParseStrict(string? raw, out SemVer version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string s = raw!;
            if (s.IndexOf(' ') >= 0 || s.IndexOf('\t') >= 0 || s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0)
            {
                return false;
            }

            string core = s;
            string? preRelease = null;
            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0)
            {
                core = s.Substring(0, dashIdx);
                preRelease = s.Substring(dashIdx + 1);
                if (preRelease.Length == 0 || !IsValidDotIdentifiers(preRelease, disallowLeadingZerosOnNumeric: true))
                {
                    return false;
                }
            }

            string[] parts = core.Split('.');
            if (parts.Length != 3)
            {
                return false;
            }

            if (!TryParseNonNegativeNoLeadingZero(parts[0], out int major) ||
                !TryParseNonNegativeNoLeadingZero(parts[1], out int minor) ||
                !TryParseNonNegativeNoLeadingZero(parts[2], out int patch))
            {
                return false;
            }

            version = new SemVer(major, minor, patch, preRelease);
            return true;
        }

        private static bool TryParseNonNegativeNoLeadingZero(string token, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            if (token.Length > 1 && token[0] == '0')
            {
                return false;
            }

            for (int i = 0; i < token.Length; i++)
            {
                if (token[i] < '0' || token[i] > '9')
                {
                    return false;
                }
            }

            return int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static bool IsValidDotIdentifiers(string raw, bool disallowLeadingZerosOnNumeric)
        {
            string[] ids = raw.Split('.');
            if (ids.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (id.Length == 0)
                {
                    return false;
                }

                bool allDigits = true;
                for (int c = 0; c < id.Length; c++)
                {
                    char ch = id[c];
                    bool isDigit = ch >= '0' && ch <= '9';
                    bool isAlpha = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z');
                    if (!isDigit && !isAlpha && ch != '-')
                    {
                        return false;
                    }
                    if (!isDigit)
                    {
                        allDigits = false;
                    }
                }

                if (disallowLeadingZerosOnNumeric && allDigits && id.Length > 1 && id[0] == '0')
                {
                    return false;
                }
            }

            return true;
        }

        public int CompareTo(SemVer other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0) return c;

            c = Minor.CompareTo(other.Minor);
            if (c != 0) return c;

            c = Patch.CompareTo(other.Patch);
            if (c != 0) return c;

            bool thisPre = !string.IsNullOrEmpty(PreRelease);
            bool otherPre = !string.IsNullOrEmpty(other.PreRelease);

            if (!thisPre && !otherPre) return 0;
            // Per SemVer 2.0.0: normal release > pre-release (e.g. 0.7.1 > 0.7.1-rc.1)
            if (!thisPre && otherPre) return 1;
            if (thisPre && !otherPre) return -1;

            string[] aParts = PreRelease!.Split('.');
            string[] bParts = other.PreRelease!.Split('.');
            int minLen = Math.Min(aParts.Length, bParts.Length);

            for (int i = 0; i < minLen; i++)
            {
                string a = aParts[i];
                string b = bParts[i];
                bool aNum = TryParseNumericIdentifier(a, out long aVal);
                bool bNum = TryParseNumericIdentifier(b, out long bVal);

                if (aNum && bNum)
                {
                    int nc = aVal.CompareTo(bVal);
                    if (nc != 0) return nc;
                }
                else if (aNum != bNum)
                {
                    // Numeric identifiers always have lower precedence than non-numeric identifiers
                    return aNum ? -1 : 1;
                }
                else
                {
                    int sc = string.CompareOrdinal(a, b);
                    if (sc != 0) return sc < 0 ? -1 : 1;
                }
            }

            return aParts.Length.CompareTo(bParts.Length);
        }

        private static bool TryParseNumericIdentifier(string token, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            for (int i = 0; i < token.Length; i++)
            {
                if (token[i] < '0' || token[i] > '9')
                {
                    return false;
                }
            }

            return long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        public bool Equals(SemVer other) => CompareTo(other) == 0;

        public override bool Equals(object? obj) => obj is SemVer other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + Major;
                hash = hash * 31 + Minor;
                hash = hash * 31 + Patch;
                hash = hash * 31 + (PreRelease != null ? StringComparer.Ordinal.GetHashCode(PreRelease) : 0);
                return hash;
            }
        }

        public override string ToString()
        {
            return string.IsNullOrEmpty(PreRelease)
                ? $"{Major}.{Minor}.{Patch}"
                : $"{Major}.{Minor}.{Patch}-{PreRelease}";
        }

        public static bool operator ==(SemVer left, SemVer right) => left.Equals(right);
        public static bool operator !=(SemVer left, SemVer right) => !left.Equals(right);
        public static bool operator <(SemVer left, SemVer right) => left.CompareTo(right) < 0;
        public static bool operator <=(SemVer left, SemVer right) => left.CompareTo(right) <= 0;
        public static bool operator >(SemVer left, SemVer right) => left.CompareTo(right) > 0;
        public static bool operator >=(SemVer left, SemVer right) => left.CompareTo(right) >= 0;
    }

    public static class FretShiftVersionParser
    {
        public static SemVer ParseResourceTextOrFallback(string? resourceText)
        {
            if (!string.IsNullOrWhiteSpace(resourceText))
            {
                string firstLine = resourceText!.Trim().TrimStart('\uFEFF');
                int nl = firstLine.IndexOfAny(new[] { '\r', '\n' });
                if (nl >= 0)
                {
                    firstLine = firstLine.Substring(0, nl).Trim();
                }

                if (SemVer.TryParse(firstLine, out SemVer parsed))
                {
                    return parsed;
                }
            }

            return SemVer.DefaultFallback;
        }
    }
}
