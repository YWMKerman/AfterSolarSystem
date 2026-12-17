using System;

namespace ASSBodyFix
{
    // Deliberately independent of Unity/KSP: metres enter this model, while
    // the caller supplies the measured conversion to mesh-local coordinates.
    internal static class EllipsoidGeometry
    {
        internal struct V3
        {
            internal double X, Y, Z;
            internal V3(double x, double y, double z) { X = x; Y = y; Z = z; }
            internal double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        }

        internal static bool Finite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }

        internal static void ValidateAxes(double equatorial, double polar)
        {
            if (!Finite(equatorial) || !Finite(polar) || equatorial <= 0.0 ||
                polar <= 0.0 || polar > equatorial)
                throw new ArgumentException("Ellipsoid axes must be finite, positive and polar <= equatorial.");
        }

        internal static V3 LocalAxes(double equatorial, double polar, double metresPerScaledUnit, V3 scale)
        {
            ValidateAxes(equatorial, polar);
            Positive(metresPerScaledUnit); Positive(scale.X); Positive(scale.Y); Positive(scale.Z);
            var result = new V3(equatorial / metresPerScaledUnit / scale.X,
                polar / metresPerScaledUnit / scale.Y, equatorial / metresPerScaledUnit / scale.Z);
            Positive(result.X); Positive(result.Y); Positive(result.Z);
            return result;
        }

        internal static void Rebuild(V3[] source, V3 sourceExtents, V3 axes,
            out V3[] positions, out V3[] normals)
        {
            if (source == null || source.Length < 6)
                throw new ArgumentException("Ellipsoid needs a nonempty spherical mesh.");
            Positive(sourceExtents.X); Positive(sourceExtents.Y); Positive(sourceExtents.Z);
            Positive(axes.X); Positive(axes.Y); Positive(axes.Z);
            positions = new V3[source.Length]; normals = new V3[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                V3 p = source[i];
                if (!Finite(p.X) || !Finite(p.Y) || !Finite(p.Z))
                    throw new ArgumentException("Source mesh has nonfinite vertices.");
                // Undo ANY previous axis-aligned flattening before applying
                // the requested physical axes. This is not a multiplicative
                // deformation of an already cached ellipsoid.
                V3 unit = new V3(p.X / sourceExtents.X, p.Y / sourceExtents.Y, p.Z / sourceExtents.Z);
                double length = unit.Length;
                if (!Finite(length) || length < 0.95 || length > 1.05)
                    throw new ArgumentException("Source mesh is not a centred sphere/ellipsoid within 5%.");
                unit = new V3(unit.X / length, unit.Y / length, unit.Z / length);
                positions[i] = new V3(unit.X * axes.X, unit.Y * axes.Y, unit.Z * axes.Z);
                // Gradient of x^2/a^2+y^2/c^2+z^2/a^2 in mesh-local space.
                // Unity transforms normals with its inverse-transpose matrix.
                V3 normal = new V3(unit.X / axes.X, unit.Y / axes.Y, unit.Z / axes.Z);
                double n = normal.Length;
                if (!Finite(n) || n <= 0.0) throw new ArgumentException("Invalid ellipsoid normal.");
                normals[i] = new V3(normal.X / n, normal.Y / n, normal.Z / n);
            }
        }

        private static void Positive(double value)
        {
            if (!Finite(value) || value <= 0.0) throw new ArgumentException("Invalid mesh scale or extent.");
        }
    }
}
