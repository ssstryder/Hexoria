using System;

namespace Hexoria.Core.Board
{
    /// <summary>
    /// String-backed ids rather than enums, so an expansion can add terrain or resources as data without editing the core.
    /// </summary>
    public readonly struct TerrainId : IEquatable<TerrainId>
    {
        public readonly string Value;
        public TerrainId(string value) => Value = value;
        public bool IsNone => string.IsNullOrEmpty(Value);
        public bool Equals(TerrainId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is TerrainId other && Equals(other);
        public override int GetHashCode() => Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        public static bool operator ==(TerrainId a, TerrainId b) => a.Equals(b);
        public static bool operator !=(TerrainId a, TerrainId b) => !a.Equals(b);
        public override string ToString() => Value ?? "none";
    }

    public readonly struct ResourceId : IEquatable<ResourceId>
    {
        public readonly string Value;
        public ResourceId(string value) => Value = value;
        public static ResourceId None => default;
        public bool IsNone => string.IsNullOrEmpty(Value);
        public bool Equals(ResourceId other) => string.Equals(Value ?? "", other.Value ?? "", StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ResourceId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? "");
        public static bool operator ==(ResourceId a, ResourceId b) => a.Equals(b);
        public static bool operator !=(ResourceId a, ResourceId b) => !a.Equals(b);
        public override string ToString() => IsNone ? "none" : Value;
    }
}
