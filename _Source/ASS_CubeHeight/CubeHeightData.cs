using System;
using System.IO;

namespace ASSCubeHeight
{
    // Pure managed numerical and file code. No Unity texture, graphics API,
    // platform-native decompressor, P/Invoke, unsafe memory or OnDemand state.
    public sealed class L16Map
    {
        public readonly int Width, Height;
        readonly byte[] pixels;
        public L16Map(int width, int height, byte[] raw)
        {
            if (width < 1 || height < 1 || raw == null || raw.LongLength != (long)width * height * 2)
                throw new ArgumentException("Invalid L16 raster dimensions.");
            Width = width; Height = height; pixels = raw;
        }
        static uint U32(byte[] b, int i)
        { return (uint)b[i] | ((uint)b[i + 1] << 8) | ((uint)b[i + 2] << 16) | ((uint)b[i + 3] << 24); }
        public static L16Map Read(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] h = new byte[128]; ReadFully(stream, h);
                if (U32(h, 0) != 0x20534444 || U32(h, 4) != 124 || U32(h, 76) != 32
                    || U32(h, 80) != 0x20000 || U32(h, 84) != 0 || U32(h, 88) != 16
                    || U32(h, 92) != 65535 || U32(h, 96) != 0 || U32(h, 100) != 0 || U32(h, 104) != 0
                    || U32(h, 112) != 0 || U32(h, 24) != 0 || U32(h, 28) > 1)
                    throw new InvalidDataException("Expected a 2D uncompressed little-endian L16 DDS without mipmaps: " + path);
                uint w = U32(h, 16), hh = U32(h, 12);
                if (w < 2 || hh < 2 || w > 32768 || hh > 32768 || (long)w * hh * 2 > Int32.MaxValue)
                    throw new InvalidDataException("Unsupported L16 dimensions: " + path);
                long length = (long)w * hh * 2;
                if (stream.Length != 128 + length || U32(h, 20) != w * 2)
                    throw new InvalidDataException("L16 file size or pitch does not match its header: " + path);
                byte[] data = new byte[(int)length]; ReadFully(stream, data);
                return new L16Map((int)w, (int)hh, data);
            }
        }
        static void ReadFully(Stream stream, byte[] bytes)
        {
            int position = 0;
            while (position < bytes.Length)
            {
                int count = stream.Read(bytes, position, bytes.Length - position);
                if (count == 0) throw new EndOfStreamException("Truncated L16 file.");
                position += count;
            }
        }
        public int Raw(int x, int y)
        { int index = (y * Width + x) * 2; return pixels[index] | (pixels[index + 1] << 8); }
        public double Normalized(int x, int y) { return Raw(x, y) / 65535.0; }
        double Legacy(int x, int y)
        {
            x %= Width; if (x < 0) x += Width;
            y = Math.Max(0, Math.Min(Height - 1, y));
            int value = Raw(x, y);
            // Matches the previous KSP HeightAlpha path rather than uint16/65535.
            float byteToFloat=1f/255f;
            float low = (value & 255) * byteToFloat, high = (value >> 8) * byteToFloat;
            return ((double)low + 255.0 * high) / 256.0;
        }
        static double Cubic(double a, double b, double c, double d, double t)
        { return (((-a + 3*b - 3*c + d)*t + (3*a - 6*b + 3*c))*t + (-3*a + 3*c))*t/6 + (a + 4*b + c)/6; }
        public double LegacyMitchell(double u, double v)
        {
            u -= Math.Floor(u); v = Math.Max(0, Math.Min(1, v));
            double x = u * Width, y = v * Height;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double tx = x - ix, ty = y - iy;
            return (float)Cubic(
                Cubic(Legacy(ix-1,iy-1), Legacy(ix,iy-1), Legacy(ix+1,iy-1), Legacy(ix+2,iy-1),tx),
                Cubic(Legacy(ix-1,iy), Legacy(ix,iy), Legacy(ix+1,iy), Legacy(ix+2,iy),tx),
                Cubic(Legacy(ix-1,iy+1), Legacy(ix,iy+1), Legacy(ix+1,iy+1), Legacy(ix+2,iy+1),tx),
                Cubic(Legacy(ix-1,iy+2), Legacy(ix,iy+2), Legacy(ix+1,iy+2), Legacy(ix+2,iy+2),tx),ty);
        }
    }

    public sealed class CubeHeightData
    {
        // Filename axis order, distinct from older APT tile indices.
        public static readonly string[] Axes = { "Xn", "Xp", "Yn", "Yp", "Zn", "Zp" };
        readonly L16Map[] faces;
        public readonly int Size;
        public CubeHeightData(L16Map[] maps)
        {
            if (maps == null || maps.Length != 6) throw new ArgumentException("Six L16 faces are required.");
            Size = maps[0].Width;
            foreach (L16Map map in maps)
                if (map.Width != Size || map.Height != Size) throw new ArgumentException("All cube faces must be equally sized squares.");
            faces = (L16Map[])maps.Clone();
        }
        public static CubeHeightData Read(string[] paths)
        {
            if (paths == null || paths.Length != 6) throw new ArgumentException("Six paths required.");
            // Preflight all paths before allocating any large buffer.
            foreach (string path in paths) if (!File.Exists(path)) throw new FileNotFoundException("Cube face missing", path);
            L16Map[] maps = new L16Map[6];
            for (int i = 0; i < 6; i++) maps[i] = L16Map.Read(paths[i]);
            return new CubeHeightData(maps);
        }
        public static void Direction(int face, double u, double v, out double x, out double y, out double z)
        {
            double a = 2*u - 1, b = 2*v - 1;
            switch (face)
            {
                case 0: x=-1; y=-b; z=a; break;
                case 1: x=1; y=-b; z=-a; break;
                case 2: x=a; y=-1; z=-b; break;
                case 3: x=a; y=1; z=b; break;
                case 4: x=-a; y=-b; z=-1; break;
                case 5: x=a; y=-b; z=1; break;
                default: throw new ArgumentOutOfRangeException("face");
            }
        }
        public static void Project(double x, double y, double z, out int face, out double u, out double v)
        {
            double ax=Math.Abs(x), ay=Math.Abs(y), az=Math.Abs(z);
            if (ax >= ay && ax >= az)
            { face=x < 0 ? 0:1; u=.5*(1+(x < 0 ? z:-z)/ax); v=.5*(1-y/ax); }
            else if (ay >= az)
            { face=y < 0 ? 2:3; u=.5*(1+x/ay); v=.5*(1+(y < 0 ? -z:z)/ay); }
            else
            { face=z < 0 ? 4:5; u=.5*(1+(z < 0 ? -x:x)/az); v=.5*(1-y/az); }
        }
        double Tap(int face, int x, int y)
        {
            return faces[face].Normalized(Math.Max(0,Math.Min(Size-1,x)),Math.Max(0,Math.Min(Size-1,y)));
        }
        public double SampleDirection(double x,double y,double z)
        {
            int face; double u,v; Project(x,y,z,out face,out u,out v);
            // Height faces use a CLOSED grid: their outer texels lie exactly on
            // cube boundaries. Matching edge samples give continuous bilinear
            // terrain without clamping a pixel-centred half-texel gap.
            double px=u*(Size-1), py=v*(Size-1);
            int ix=(int)Math.Floor(px),iy=(int)Math.Floor(py);
            double tx=px-ix,ty=py-iy;
            double lo=Tap(face,ix,iy)*(1-tx)+Tap(face,ix+1,iy)*tx;
            double hi=Tap(face,ix,iy+1)*(1-tx)+Tap(face,ix+1,iy+1)*tx;
            return lo*(1-ty)+hi*ty;
        }
        public double SampleUV(double u,double v)
        {
            double theta=2*Math.PI*u, phi=Math.PI*v, s=Math.Sin(phi);
            return SampleDirection(Math.Sin(theta)*s,-Math.Cos(phi),Math.Cos(theta)*s);
        }
    }
}
