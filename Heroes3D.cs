using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MusicDot
{
    public struct JointAnim
    {
        public Animatable Target;
        public DependencyProperty Property;
        public DoubleAnimationUsingKeyFrames Animation;
    }

    public class Hero3D
    {
        public string Name;
        public Canvas Element;
        public List<JointAnim> Animations = new List<JointAnim>();
    }

    public static class Heroes3D
    {
        // ----- Geometry builders (CCW outward winding, +Y up, +Z front, +X left) -----

        struct RingSpec
        {
            public double Y, Rx, Rz, Ox, Oz;
            public RingSpec(double y, double rx, double rz, double oz = 0, double ox = 0)
            {
                Y = y; Rx = rx; Rz = rz; Ox = ox; Oz = oz;
            }
        }

        // Lathe from top ring (v=0) to bottom ring (v=1). u=0.5 faces +Z front; viewer left=-X (u=0.25), viewer right=+X (u=0.75).
        static MeshGeometry3D MakeLathe(RingSpec[] rings, int segs, bool capTop = true, bool capBottom = true)
        {
            var mesh = new MeshGeometry3D();
            int rCount = rings.Length;
            int cols = segs + 1;

            for (int r = 0; r < rCount; r++)
            {
                double v = rCount == 1 ? 0 : (double)r / (rCount - 1);
                var rs = rings[r];
                for (int s = 0; s <= segs; s++)
                {
                    double u = (double)s / segs;
                    double phi = 2.0 * Math.PI * u;
                    double x = rs.Ox - rs.Rx * Math.Sin(phi);
                    double z = rs.Oz - rs.Rz * Math.Cos(phi);
                    mesh.Positions.Add(new Point3D(x, rs.Y, z));
                    mesh.TextureCoordinates.Add(new Point(u, v));
                }
            }

            for (int r = 0; r < rCount - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i00 = r * cols + s;
                    int i01 = i00 + 1;
                    int i10 = (r + 1) * cols + s;
                    int i11 = i10 + 1;
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i10);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i01);
                }
            }

            if (capTop && (rings[0].Rx > 0.001 || rings[0].Rz > 0.001))
            {
                int ci = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(rings[0].Ox, rings[0].Y, rings[0].Oz));
                mesh.TextureCoordinates.Add(new Point(0.5, 0.0));
                for (int s = 0; s < segs; s++)
                {
                    mesh.TriangleIndices.Add(ci);
                    mesh.TriangleIndices.Add(s);
                    mesh.TriangleIndices.Add(s + 1);
                }
            }

            if (capBottom && (rings[rCount - 1].Rx > 0.001 || rings[rCount - 1].Rz > 0.001))
            {
                int baseIdx = (rCount - 1) * cols;
                int ci = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(rings[rCount - 1].Ox, rings[rCount - 1].Y, rings[rCount - 1].Oz));
                mesh.TextureCoordinates.Add(new Point(0.5, 1.0));
                for (int s = 0; s < segs; s++)
                {
                    mesh.TriangleIndices.Add(ci);
                    mesh.TriangleIndices.Add(baseIdx + s + 1);
                    mesh.TriangleIndices.Add(baseIdx + s);
                }
            }

            ComputeSmoothNormals(mesh, rCount, cols);
            mesh.Freeze();
            return mesh;
        }

        static void ComputeSmoothNormals(MeshGeometry3D mesh, int rings, int cols)
        {
            var norms = new Vector3D[mesh.Positions.Count];
            for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
            {
                int a = mesh.TriangleIndices[i], b = mesh.TriangleIndices[i + 1], c = mesh.TriangleIndices[i + 2];
                Vector3D n = Vector3D.CrossProduct(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
                norms[a] += n; norms[b] += n; norms[c] += n;
            }
            for (int r = 0; r < rings; r++)
            {
                int a = r * cols, b = a + cols - 1;
                Vector3D sum = norms[a] + norms[b];
                norms[a] = sum; norms[b] = sum;
            }
            for (int i = 0; i < norms.Length; i++)
            {
                if (norms[i].LengthSquared > 1e-10) norms[i].Normalize();
                else norms[i] = new Vector3D(0, 1, 0);
                mesh.Normals.Add(norms[i]);
            }
        }

        static MeshGeometry3D MakeEllipsoid(double rx, double ry, double rz, int latSegs = 16, int lonSegs = 24, double cx = 0, double cy = 0, double cz = 0)
        {
            var rings = new RingSpec[latSegs + 1];
            for (int i = 0; i <= latSegs; i++)
            {
                double t = Math.PI * i / latSegs;
                double s = Math.Sin(t);
                rings[i] = new RingSpec(cy + ry * Math.Cos(t), Math.Max(0.0005, rx * s), Math.Max(0.0005, rz * s), cz, cx);
            }
            return MakeLathe(rings, lonSegs, false, false);
        }

        // Tapered heroic head: wider at cranium/brow, cleanly sculpted jaw/chin!
        static MeshGeometry3D MakeSculptedHead(double scaleX = 1.0, double scaleY = 1.0, double scaleZ = 1.0)
        {
            return MakeLathe(new[]
            {
                new RingSpec(0.395 * scaleY, 0.015 * scaleX, 0.016 * scaleZ, -0.01),
                new RingSpec(0.372 * scaleY, 0.105 * scaleX, 0.120 * scaleZ, -0.008),
                new RingSpec(0.320 * scaleY, 0.152 * scaleX, 0.168 * scaleZ, -0.002),
                new RingSpec(0.245 * scaleY, 0.160 * scaleX, 0.178 * scaleZ, 0.014), // brow/temples
                new RingSpec(0.170 * scaleY, 0.148 * scaleX, 0.168 * scaleZ, 0.020), // cheekbones
                new RingSpec(0.102 * scaleY, 0.126 * scaleX, 0.148 * scaleZ, 0.024), // jaw
                new RingSpec(0.048 * scaleY, 0.092 * scaleX, 0.118 * scaleZ, 0.028), // chin
                new RingSpec(0.022 * scaleY, 0.045 * scaleX, 0.062 * scaleZ, 0.018),
            }, 28, true, true);
        }

        // Smooth muscular limb segment with integrated rounded end caps for seamless bending
        static MeshGeometry3D MakeLimb(double topR, double muscleR, double botR, double length, double zScale = 1.0, double musclePos = 0.34, int segs = 22)
        {
            var rings = new[]
            {
                new RingSpec(topR * 0.42, topR * 0.48, topR * 0.48 * zScale),
                new RingSpec(topR * 0.18, topR * 0.85, topR * 0.85 * zScale),
                new RingSpec(0.0, topR * 0.98, topR * 0.98 * zScale),
                new RingSpec(-length * (musclePos * 0.6), topR, topR * 1.04 * zScale, 0.005),
                new RingSpec(-length * musclePos, muscleR, muscleR * 1.06 * zScale, 0.008),
                new RingSpec(-length * 0.68, (muscleR + botR) * 0.5, (muscleR + botR) * 0.52 * zScale, 0.002),
                new RingSpec(-length * 0.90, botR, botR * zScale),
                new RingSpec(-length, botR * 0.92, botR * 0.92 * zScale),
                new RingSpec(-length - botR * 0.36, botR * 0.42, botR * 0.42 * zScale),
            };
            return MakeLathe(rings, segs, true, true);
        }

        static MeshGeometry3D MakeBox(double w, double h, double d, double cx = 0, double cy = 0, double cz = 0)
        {
            double hw = w / 2, hh = h / 2, hd = d / 2;
            var mesh = new MeshGeometry3D();
            Point3D[] p =
            {
                new Point3D(cx - hw, cy - hh, cz + hd), new Point3D(cx + hw, cy - hh, cz + hd),
                new Point3D(cx + hw, cy + hh, cz + hd), new Point3D(cx - hw, cy + hh, cz + hd),
                new Point3D(cx + hw, cy - hh, cz - hd), new Point3D(cx - hw, cy - hh, cz - hd),
                new Point3D(cx - hw, cy + hh, cz - hd), new Point3D(cx + hw, cy + hh, cz - hd),
            };
            int[,] faces = { {0,1,2,3}, {4,5,6,7}, {1,4,7,2}, {5,0,3,6}, {3,2,7,6}, {5,4,1,0} };
            Vector3D[] ns = { new Vector3D(0,0,1), new Vector3D(0,0,-1), new Vector3D(1,0,0), new Vector3D(-1,0,0), new Vector3D(0,1,0), new Vector3D(0,-1,0) };
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                for (int k = 0; k < 4; k++) { mesh.Positions.Add(p[faces[f, k]]); mesh.Normals.Add(ns[f]); }
                mesh.TextureCoordinates.Add(new Point(0, 1)); mesh.TextureCoordinates.Add(new Point(1, 1));
                mesh.TextureCoordinates.Add(new Point(1, 0)); mesh.TextureCoordinates.Add(new Point(0, 0));
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b + 2);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 3);
            }
            mesh.Freeze();
            return mesh;
        }

        static MeshGeometry3D MakeCone(double baseRx, double baseRz, double height, double tiltX = 0, double tiltZ = 0, int segs = 14)
        {
            var rings = new[]
            {
                new RingSpec(height, 0.002, 0.002, tiltZ, tiltX),
                new RingSpec(height * 0.72, baseRx * 0.34, baseRz * 0.34, tiltZ * 0.68, tiltX * 0.68),
                new RingSpec(height * 0.38, baseRx * 0.70, baseRz * 0.70, tiltZ * 0.34, tiltX * 0.34),
                new RingSpec(0, baseRx, baseRz, 0, 0),
            };
            return MakeLathe(rings, segs, false, true);
        }

        static MeshGeometry3D MakeCurvedSheet(int rows, int cols, Func<double, double, Point3D> eval)
        {
            var mesh = new MeshGeometry3D();
            for (int r = 0; r <= rows; r++)
            {
                double v = (double)r / rows;
                for (int c = 0; c <= cols; c++)
                {
                    double u = (double)c / cols;
                    mesh.Positions.Add(eval(u, v));
                    mesh.TextureCoordinates.Add(new Point(u, v));
                }
            }
            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i00 = r * stride + c, i01 = i00 + 1, i10 = (r + 1) * stride + c, i11 = i10 + 1;
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i10); mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i01);
                }
            }
            var norms = new Vector3D[mesh.Positions.Count];
            for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
            {
                int a = mesh.TriangleIndices[i], b = mesh.TriangleIndices[i + 1], c = mesh.TriangleIndices[i + 2];
                Vector3D n = Vector3D.CrossProduct(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
                norms[a] += n; norms[b] += n; norms[c] += n;
            }
            for (int i = 0; i < norms.Length; i++)
            {
                if (norms[i].LengthSquared > 1e-10) norms[i].Normalize();
                else norms[i] = new Vector3D(0, 0, -1);
                mesh.Normals.Add(norms[i]);
            }
            mesh.Freeze();
            return mesh;
        }

        // Solid crescent moon blade with clean bevel rims (non-crossing, visible from every angle!)
        static MeshGeometry3D MakeCrescent(double outerR, double innerR, double shiftX, double thickness, int segs = 22)
        {
            var mesh = new MeshGeometry3D();
            double hz = thickness / 2.0;
            var outer = new Point[segs + 1];
            var inner = new Point[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                double a = -Math.PI * 0.72 + Math.PI * 1.44 * t;
                // Sweep outer arc centered around -X -> clean non-crossing C-crescent opening toward +X.
                double ang = Math.PI + a;
                double ox = outerR * Math.Cos(ang);
                double oy = outerR * Math.Sin(ang);
                outer[i] = new Point(ox, oy);
                double bulge = Math.Sin(Math.PI * t);
                double rad = outerR * (1.0 - (1.0 - innerR / outerR) * bulge);
                inner[i] = new Point(rad * Math.Cos(ang) + shiftX * bulge, oy * (1.0 - 0.14 * bulge));
            }
            for (int i = 0; i < segs; i++)
            {
                // Front (+Z)
                int b = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(outer[i].X, outer[i].Y, hz));
                mesh.Positions.Add(new Point3D(outer[i + 1].X, outer[i + 1].Y, hz));
                mesh.Positions.Add(new Point3D(inner[i + 1].X, inner[i + 1].Y, hz));
                mesh.Positions.Add(new Point3D(inner[i].X, inner[i].Y, hz));
                for (int k = 0; k < 4; k++) { mesh.Normals.Add(new Vector3D(0, 0, 1)); mesh.TextureCoordinates.Add(new Point(0.5, 0.5)); }
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b + 2);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 3);
                // Back (-Z)
                b = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(outer[i].X, outer[i].Y, -hz));
                mesh.Positions.Add(new Point3D(inner[i].X, inner[i].Y, -hz));
                mesh.Positions.Add(new Point3D(inner[i + 1].X, inner[i + 1].Y, -hz));
                mesh.Positions.Add(new Point3D(outer[i + 1].X, outer[i + 1].Y, -hz));
                for (int k = 0; k < 4; k++) { mesh.Normals.Add(new Vector3D(0, 0, -1)); mesh.TextureCoordinates.Add(new Point(0.5, 0.5)); }
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b + 2);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 3);
                // Outer rim
                b = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(outer[i].X, outer[i].Y, -hz));
                mesh.Positions.Add(new Point3D(outer[i + 1].X, outer[i + 1].Y, -hz));
                mesh.Positions.Add(new Point3D(outer[i + 1].X, outer[i + 1].Y, hz));
                mesh.Positions.Add(new Point3D(outer[i].X, outer[i].Y, hz));
                Vector3D on = new Vector3D(outer[i].X, outer[i].Y, 0); if (on.LengthSquared > 1e-8) on.Normalize();
                for (int k = 0; k < 4; k++) { mesh.Normals.Add(on); mesh.TextureCoordinates.Add(new Point(0.5, 0.5)); }
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b + 2);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 3);
                // Inner rim
                b = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(inner[i].X, inner[i].Y, hz));
                mesh.Positions.Add(new Point3D(inner[i + 1].X, inner[i + 1].Y, hz));
                mesh.Positions.Add(new Point3D(inner[i + 1].X, inner[i + 1].Y, -hz));
                mesh.Positions.Add(new Point3D(inner[i].X, inner[i].Y, -hz));
                Vector3D inn = new Vector3D(-inner[i].X, -inner[i].Y, 0); if (inn.LengthSquared > 1e-8) inn.Normalize();
                for (int k = 0; k < 4; k++) { mesh.Normals.Add(inn); mesh.TextureCoordinates.Add(new Point(0.5, 0.5)); }
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b + 2);
                mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 3);
            }
            mesh.Freeze();
            return mesh;
        }

        // Sculpted heroic hood wrapping behind & over head (leaves open dark cavity in front for glowing eyes!)
        static MeshGeometry3D MakeHood()
        {
            return MakeCurvedSheet(14, 18, (u, v) =>
            {
                // u sweeps around from right-front (0) -> back (0.5) -> left-front (1)
                double angle = (u - 0.5) * 1.44 * Math.PI;
                // v goes from pointed top crown (0) down to draped shoulder collar (1)
                double y = 0.408 - 0.46 * Math.Pow(v, 0.88);
                double pointPeak = (1.0 - v) * (1.0 - v);
                double rSide = 0.112 + 0.128 * Math.Sin(Math.Min(1.0, v * 1.15) * Math.PI * 0.65);
                double rBack = 0.132 + 0.135 * Math.Sin(Math.Min(1.0, v * 1.15) * Math.PI * 0.62);
                double browOverhang = 0.082 * Math.Pow(Math.Abs(u - 0.5) * 2.0, 2.0) * Math.Sin(v * Math.PI);
                double tipBack = -0.15 * pointPeak;
                double x = rSide * Math.Sin(angle);
                double z = -rBack * Math.Cos(angle) + browOverhang + tipBack;
                if (v > 0.78)
                {
                    double flare = (v - 0.78) / 0.22;
                    x *= 1.0 + 0.28 * flare;
                    z *= 1.0 + 0.16 * flare;
                }
                return new Point3D(x, y, z);
            });
        }

        static GeometryModel3D MakeGroundShadow(double rx, double rz)
        {
            var mesh = new MeshGeometry3D();
            int segs = 24;
            mesh.Positions.Add(new Point3D(0, 0.005, 0));
            mesh.Normals.Add(new Vector3D(0, 1, 0));
            mesh.TextureCoordinates.Add(new Point(0.5, 0.5));
            for (int s = 0; s <= segs; s++)
            {
                double a = 2 * Math.PI * s / segs;
                mesh.Positions.Add(new Point3D(rx * Math.Cos(a), 0.005, rz * Math.Sin(a)));
                mesh.Normals.Add(new Vector3D(0, 1, 0));
                mesh.TextureCoordinates.Add(new Point(0.5 + 0.5 * Math.Cos(a), 0.5 + 0.5 * Math.Sin(a)));
            }
            for (int s = 1; s <= segs; s++)
            {
                mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(s + 1); mesh.TriangleIndices.Add(s);
            }
            mesh.Freeze();
            var rb = new RadialGradientBrush
            {
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(180, 0, 0, 0), 0.0),
                    new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.55),
                    new GradientStop(Color.FromArgb(0, 0, 0, 0), 1.0),
                }
            };
            rb.Freeze();
            var mat = new DiffuseMaterial(rb); mat.Freeze();
            return new GeometryModel3D(mesh, mat);
        }

        // ----- Materials & Textures -----

        static Color Hex(string h) { return (Color)ColorConverter.ConvertFromString(h); }

        static MaterialGroup MakeMat(Brush diffuse, string specHex = "#484848", double specPow = 44, string emissiveHex = null)
        {
            var g = new MaterialGroup();
            g.Children.Add(new DiffuseMaterial(diffuse));
            if (specHex != null) g.Children.Add(new SpecularMaterial(new SolidColorBrush(Hex(specHex)), specPow));
            if (emissiveHex != null) g.Children.Add(new EmissiveMaterial(new SolidColorBrush(Hex(emissiveHex))));
            g.Freeze();
            return g;
        }

        static MaterialGroup MakeSolidMat(string hex, string specHex = "#505050", double specPow = 45, string emissiveHex = null)
        {
            var b = new SolidColorBrush(Hex(hex)); b.Freeze();
            return MakeMat(b, specHex, specPow, emissiveHex);
        }

        static MaterialGroup MakeGlowMat(string hex)
        {
            var g = new MaterialGroup();
            var b = new SolidColorBrush(Hex(hex)); b.Freeze();
            g.Children.Add(new DiffuseMaterial(b));
            g.Children.Add(new EmissiveMaterial(b));
            g.Freeze();
            return g;
        }

        static ImageBrush RenderTex(int w, int h, Action<DrawingContext> draw)
        {
            // Heroes display inside ~100x44 viewports, so scaling 1024->256 / 512->128 keeps 3-6x supersampling at 1/16th the RAM.
            int tw = Math.Max(128, w / 4);
            int th = Math.Max(128, h / 4);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform((double)tw / w, (double)th / h));
                draw(dc);
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(tw, th, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            var ib = new ImageBrush(rtb) { Stretch = Stretch.Fill, TileMode = TileMode.None };
            RenderOptions.SetBitmapScalingMode(ib, BitmapScalingMode.HighQuality);
            ib.Freeze();
            return ib;
        }

        // Soft baked pectoral/ab shadow shading drawn over any chest texture
        static void PaintMuscleShading(DrawingContext dc, double w, double h, byte alpha = 55)
        {
            var sideShade = new LinearGradientBrush(Color.FromArgb(alpha, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 0);
            dc.DrawRectangle(sideShade, null, new Rect(w * 0.16, 0, w * 0.18, h));
            var sideShadeR = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(alpha, 0, 0, 0), 0);
            dc.DrawRectangle(sideShadeR, null, new Rect(w * 0.66, 0, w * 0.18, h));
            var pecShade = new RadialGradientBrush(Color.FromArgb((byte)(alpha + 25), 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
            dc.DrawEllipse(pecShade, null, new Point(w * 0.5, h * 0.44), w * 0.22, h * 0.09);
            var waistShade = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb((byte)(alpha + 15), 0, 0, 0), 90);
            dc.DrawRectangle(waistShade, null, new Rect(0, h * 0.65, w, h * 0.35));
            // Subtle pec highlight
            var pecGlow = new RadialGradientBrush(Color.FromArgb(40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            dc.DrawEllipse(pecGlow, null, new Point(w * 0.43, h * 0.30), w * 0.09, h * 0.07);
            dc.DrawEllipse(pecGlow, null, new Point(w * 0.57, h * 0.30), w * 0.09, h * 0.07);
        }

        static GeometryModel3D Part(MeshGeometry3D mesh, Material mat, Transform3D xform = null, Material backMat = null)
        {
            var gm = new GeometryModel3D(mesh, mat);
            if (backMat != null) gm.BackMaterial = backMat;
            if (xform != null) gm.Transform = xform;
            return gm;
        }

        static Transform3D Place(double x, double y, double z, double rx = 0, double ry = 0, double rz = 0)
        {
            var tg = new Transform3DGroup();
            if (rx != 0) tg.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), rx)));
            if (ry != 0) tg.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), ry)));
            if (rz != 0) tg.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), rz)));
            if (x != 0 || y != 0 || z != 0) tg.Children.Add(new TranslateTransform3D(x, y, z));
            return tg;
        }

        static AxisAngleRotation3D MakePivot(out Model3DGroup pivot, double x, double y, double z, Vector3D axis, double initialAngle = 0)
        {
            pivot = new Model3DGroup();
            var rot = new AxisAngleRotation3D(axis, initialAngle);
            var tg = new Transform3DGroup();
            tg.Children.Add(new RotateTransform3D(rot));
            tg.Children.Add(new TranslateTransform3D(x, y, z));
            pivot.Transform = tg;
            return rot;
        }

        static DoubleAnimationUsingKeyFrames MakeRun(Func<double, double> fn, int ms, double phaseOffset = 0, int steps = 24)
        {
            var anim = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(ms), RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(anim, 30);
            for (int i = 0; i <= steps; i++)
            {
                double a = (i / (double)steps) * 2.0 * Math.PI + phaseOffset;
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(fn(a), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms * i / (double)steps))));
            }
            anim.Freeze();
            return anim;
        }

        static void AddAnim(Hero3D hero, Animatable target, DependencyProperty prop, Func<double, double> fn, int ms, double phase = 0, int steps = 24)
        {
            hero.Animations.Add(new JointAnim { Target = target, Property = prop, Animation = MakeRun(fn, ms, phase, steps) });
        }

        // Studio 4-light rig & pixel-exact music-line grounding (sleek horizontal-friendly viewport!)
        static Hero3D WrapViewport(string name, Model3DGroup modelRoot, double widthPx = 88, double heightPx = 48, double fovDeg = 48.0, double camDist = 7.4, double lookY = 1.12, double yawDeg = 52, double pitchCam = 1.24)
        {
            var vp = new Viewport3D { Width = widthPx, Height = heightPx, IsHitTestVisible = false, ClipToBounds = false };
            double rad = fovDeg * Math.PI / 180.0;
            double wVis = 2.0 * camDist * Math.Tan(rad / 2.0);
            double hVis = wVis * (heightPx / widthPx);
            double pyFeet = heightPx * (0.5 + lookY / hVis);

            vp.Camera = new PerspectiveCamera
            {
                Position = new Point3D(0, pitchCam, camDist),
                LookDirection = new Vector3D(0, lookY - pitchCam, -camDist),
                UpDirection = new Vector3D(0, 1, 0),
                FieldOfView = fovDeg,
                NearPlaneDistance = 0.5,
                FarPlaneDistance = 50
            };

            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Hex("#6E7890")));
            lights.Children.Add(new DirectionalLight(Hex("#FFF7EA"), new Vector3D(-0.44, -0.58, -0.95)));
            lights.Children.Add(new DirectionalLight(Hex("#90DCFF"), new Vector3D(0.95, -0.22, 0.55)));
            lights.Children.Add(new DirectionalLight(Hex("#62769A"), new Vector3D(0.65, -0.20, -0.80)));
            lights.Children.Add(new DirectionalLight(Hex("#547096"), new Vector3D(0.0, 1.0, -0.35)));

            var rootTransform = new Transform3DGroup();
            rootTransform.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), yawDeg)));
            modelRoot.Transform = rootTransform;

            var scene = new Model3DGroup();
            scene.Children.Add(lights);
            scene.Children.Add(modelRoot);
            vp.Children.Add(new ModelVisual3D { Content = scene });

            var canvas = new Canvas { IsHitTestVisible = false };
            Canvas.SetLeft(vp, -widthPx / 2.0);
            Canvas.SetTop(vp, -pyFeet + 0.5);
            canvas.Children.Add(vp);
            return new Hero3D { Name = name, Element = canvas };
        }

        // High-detail sculpted heroic torso (y=0 at waist, y=0.63 at neck base)
        static MeshGeometry3D MakeHeroTorso(double chestScale = 1.0, double waistScale = 1.0)
        {
            return MakeLathe(new[]
            {
                new RingSpec(0.64, 0.120, 0.102, -0.005),
                new RingSpec(0.60, 0.180 * chestScale, 0.125, -0.005), // sculpted traps
                new RingSpec(0.55, 0.275 * chestScale, 0.165, 0.005),  // broad deltoid base
                new RingSpec(0.46, 0.292 * chestScale, 0.204, 0.036),  // full sculpted chest / pecs
                new RingSpec(0.36, 0.256 * chestScale, 0.184, 0.030),  // lower pec curve
                new RingSpec(0.26, 0.214 * waistScale, 0.160, 0.014),  // upper abs
                new RingSpec(0.14, 0.188 * waistScale, 0.144, 0.004),  // tapered waist
                new RingSpec(0.03, 0.198 * waistScale, 0.150, 0.000),  // belt line
                new RingSpec(-0.08, 0.214 * waistScale, 0.155, -0.002),
                new RingSpec(-0.14, 0.105, 0.095, 0.000),
            }, 30, true, true);
        }

        // Sculpted tactical boot + instep + sole plate resting flat at y = -shinLen
        static void AddSculptedBoot(Model3DGroup shin, double shinLen, Material legMat, Material bootMat, Material soleMat, double footScale = 1.0, Material cuffMat = null, double bootStart = 0.34)
        {
            // Upper calf in leg material
            shin.Children.Add(Part(MakeLimb(0.092, 0.090, 0.072, shinLen * (bootStart + 0.08), 1.06, 0.35, 20), legMat));
            // Lower shin in boot material
            shin.Children.Add(Part(MakeLimb(0.084, 0.080, 0.068, shinLen * (0.86 - bootStart), 1.06, 0.28, 20), bootMat, Place(0, -shinLen * bootStart, 0)));
            // Boot cuff rim
            if (cuffMat != null)
            {
                shin.Children.Add(Part(MakeLathe(new[]
                {
                    new RingSpec(-shinLen * bootStart + 0.025, 0.095, 0.102, 0.014),
                    new RingSpec(-shinLen * bootStart - 0.020, 0.093, 0.099, 0.010),
                    new RingSpec(-shinLen * bootStart - 0.042, 0.084, 0.090, 0.006),
                }, 22, true, true), cuffMat));
            }
            // Foot upper (heel + arch + toe box pointing +Z)
            double ankleY = -shinLen + 0.080;
            shin.Children.Add(Part(MakeLathe(new[]
            {
                new RingSpec(ankleY + 0.055, 0.068 * footScale, 0.082 * footScale, 0.010),
                new RingSpec(ankleY - 0.012, 0.073 * footScale, 0.122 * footScale, 0.048 * footScale),
                new RingSpec(-shinLen + 0.032, 0.078 * footScale, 0.146 * footScale, 0.068 * footScale),
                new RingSpec(-shinLen + 0.016, 0.076 * footScale, 0.144 * footScale, 0.068 * footScale),
            }, 22, true, true), bootMat));
            // Crisp flat treaded sole plate at exact y = -shinLen
            shin.Children.Add(Part(MakeLathe(new[]
            {
                new RingSpec(-shinLen + 0.022, 0.079 * footScale, 0.149 * footScale, 0.068 * footScale),
                new RingSpec(-shinLen + 0.004, 0.076 * footScale, 0.146 * footScale, 0.068 * footScale),
                new RingSpec(-shinLen, 0.068 * footScale, 0.138 * footScale, 0.068 * footScale),
            }, 20, true, true), soleMat));
        }

        // Sculpted clenched hero fist with thumb & knuckle edge (pointing down from forearm tip)
        static void AddFist(Model3DGroup ep, double handY, Material mat, double scale = 1.0, Material accent = null)
        {
            ep.Children.Add(Part(MakeEllipsoid(0.062 * scale, 0.066 * scale, 0.064 * scale, 12, 16, 0, handY, 0.008), mat));
            // Curled fingers front ridge
            ep.Children.Add(Part(MakeBox(0.086 * scale, 0.056 * scale, 0.042 * scale, 0, handY - 0.022 * scale, 0.042 * scale), mat));
            // Thumb tucked across side
            ep.Children.Add(Part(MakeEllipsoid(0.024 * scale, 0.044 * scale, 0.024 * scale, 8, 10, 0.040 * scale, handY + 0.002, 0.038 * scale), mat));
            if (accent != null)
                ep.Children.Add(Part(MakeBox(0.082 * scale, 0.020 * scale, 0.022 * scale, 0, handY + 0.028 * scale, 0.048 * scale), accent));
        }

        // Smooth athletic walk cycle anchored so feet stay grounded on the music line
        static void BindWalk(Hero3D hero, TranslateTransform3D bob, AxisAngleRotation3D torsoPitch, AxisAngleRotation3D torsoYaw,
            AxisAngleRotation3D headPitch, AxisAngleRotation3D lThigh, AxisAngleRotation3D lKnee,
            AxisAngleRotation3D rThigh, AxisAngleRotation3D rKnee, AxisAngleRotation3D lArm, AxisAngleRotation3D lElbow,
            AxisAngleRotation3D rArm, AxisAngleRotation3D rElbow,
            int stepMs, double thighSwing, double kneeMax, double armSwing, double elbowBase, double elbowSwing, double baseLean, double bobAmp, double twistAmp)
        {
            AddAnim(hero, lThigh, AxisAngleRotation3D.AngleProperty, a => -thighSwing * Math.Cos(a) - 2, stepMs, 0);
            AddAnim(hero, rThigh, AxisAngleRotation3D.AngleProperty, a => -thighSwing * Math.Cos(a) - 2, stepMs, Math.PI);
            AddAnim(hero, lKnee, AxisAngleRotation3D.AngleProperty, a => 5 + kneeMax * Math.Pow((1 + Math.Cos(a - 4.55)) / 2.0, 2.3), stepMs, 0);
            AddAnim(hero, rKnee, AxisAngleRotation3D.AngleProperty, a => 5 + kneeMax * Math.Pow((1 + Math.Cos(a - 4.55)) / 2.0, 2.3), stepMs, Math.PI);
            AddAnim(hero, lArm, AxisAngleRotation3D.AngleProperty, a => armSwing * Math.Cos(a), stepMs, 0);
            AddAnim(hero, rArm, AxisAngleRotation3D.AngleProperty, a => armSwing * Math.Cos(a), stepMs, Math.PI);
            AddAnim(hero, lElbow, AxisAngleRotation3D.AngleProperty, a => elbowBase - elbowSwing * (0.5 - 0.5 * Math.Cos(a)), stepMs, 0);
            AddAnim(hero, rElbow, AxisAngleRotation3D.AngleProperty, a => elbowBase - elbowSwing * (0.5 - 0.5 * Math.Cos(a)), stepMs, Math.PI);
            AddAnim(hero, bob, TranslateTransform3D.OffsetYProperty, a => bobAmp * (0.5 - 0.5 * Math.Cos(2 * a)), stepMs, 0);
            AddAnim(hero, torsoPitch, AxisAngleRotation3D.AngleProperty, a => baseLean + 2.0 * Math.Cos(2 * a), stepMs, 0);
            AddAnim(hero, torsoYaw, AxisAngleRotation3D.AngleProperty, a => twistAmp * Math.Cos(a), stepMs, 0);
            if (headPitch != null)
                AddAnim(hero, headPitch, AxisAngleRotation3D.AngleProperty, a => -baseLean * 0.55 + 1.8 * Math.Sin(2 * a), stepMs, 0);
        }

        // =========================================================================
        // 1. IRON MAN (Mark 85 Armored Sculpt — Metallic Crimson, Brushed Gold, Hex Arc)
        // =========================================================================
        public static Hero3D BuildIronMan()
        {
            var redArmor = MakeSolidMat("#C41320", "#FFDFA8", 112);
            var deepRed = MakeSolidMat("#850B14", "#FFB088", 90);
            var goldArmor = MakeSolidMat("#E2B034", "#FFF8CC", 142);
            var titanium = MakeSolidMat("#3D4554", "#C8D4E4", 82);
            var cyanGlow = MakeGlowMat("#5CEBFF");
            var whiteCyan = MakeGlowMat("#EFFFFF");

            var torsoTex = RenderTex(1024, 1024, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#C41320")), null, new Rect(0, 0, 1024, 1024));
                var gold = new SolidColorBrush(Hex("#E2B034"));
                var tit = new SolidColorBrush(Hex("#353D4B"));
                var dark = new Pen(new SolidColorBrush(Hex("#42060B")), 8);
                var seam = new Pen(new SolidColorBrush(Hex("#240407")), 5);
                // Side gold oblique armor plates & dark titanium flex ribs
                dc.DrawGeometry(tit, dark, Geometry.Parse("M250,480 L380,480 L380,820 L250,820 Z"));
                dc.DrawGeometry(tit, dark, Geometry.Parse("M644,480 L774,480 L774,820 L644,820 Z"));
                dc.DrawGeometry(gold, dark, Geometry.Parse("M285,510 L395,530 L385,785 L295,795 Z"));
                dc.DrawGeometry(gold, dark, Geometry.Parse("M739,510 L629,530 L639,785 L729,795 Z"));
                // Gold collarbone & trap vents
                dc.DrawGeometry(gold, dark, Geometry.Parse("M362,112 L472,174 L438,242 L322,170 Z"));
                dc.DrawGeometry(gold, dark, Geometry.Parse("M662,112 L552,174 L586,242 L702,170 Z"));
                // Segmented red abs panel seams
                dc.DrawGeometry(null, seam, Geometry.Parse("M345,305 L512,395 L679,305 M398,470 L626,470 M408,595 L616,595 M420,715 L604,715 M512,395 L512,835"));
                // Gold pelvis belt plates
                dc.DrawRectangle(gold, dark, new Rect(355, 810, 314, 72));
                dc.DrawLine(seam, new Point(455, 810), new Point(455, 882));
                dc.DrawLine(seam, new Point(569, 810), new Point(569, 882));
                // Glowing Arc Reactor surround
                dc.DrawEllipse(new SolidColorBrush(Hex("#1B2D3A")), new Pen(gold, 16), new Point(512, 312), 78, 78);
                dc.DrawEllipse(new SolidColorBrush(Hex("#80F8FF")), null, new Point(512, 312), 48, 48);
                // Back wing armor plates
                dc.DrawRectangle(gold, dark, new Rect(28, 220, 96, 230));
                dc.DrawRectangle(gold, dark, new Rect(900, 220, 96, 230));
                PaintMuscleShading(dc, 1024, 1024, 65);
            });
            var torsoMat = MakeMat(torsoTex, "#FFD598", 108);

            var helmetTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#C41320")), null, new Rect(0, 0, 512, 512));
                var gold = new SolidColorBrush(Hex("#E7B438"));
                var dark = new Pen(new SolidColorBrush(Hex("#3E070A")), 6);
                // Iconic sleek Mark 85 gold faceplate
                dc.DrawGeometry(gold, dark, Geometry.Parse(
                    "M166,86 L220,86 L236,138 L276,138 L292,86 L346,86 L360,248 L334,386 L296,422 L216,422 L178,386 L152,248 Z"));
                // Sharp sculpted brow & cheek planes
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#7A4212")), 5), new Point(192, 206), new Point(320, 206));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#5C2C0C")), 8), new Point(214, 344), new Point(298, 344));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#8C5016")), 4), new Point(194, 290), new Point(214, 344));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#8C5016")), 4), new Point(318, 290), new Point(298, 344));
                // Ear speaker discs
                dc.DrawEllipse(gold, dark, new Point(108, 250), 28, 36);
                dc.DrawEllipse(gold, dark, new Point(404, 250), 28, 36);
                PaintMuscleShading(dc, 512, 512, 42);
            });
            var helmetMat = MakeMat(helmetTex, "#FFEAA0", 125);

            var root = new Model3DGroup();
            root.Children.Add(MakeGroundShadow(0.46, 0.20));
            // Hovering supersonic flight wrapper pitched horizontally forward (+76° around +X), tight above music line!
            var flyBob = new TranslateTransform3D(0, 0.56, 0.06);
            var flyPitch = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 76);
            var flyRoll = new AxisAngleRotation3D(new Vector3D(0, 0, 1), 0);
            var body = new Model3DGroup();
            var bodyXf = new Transform3DGroup();
            bodyXf.Children.Add(new TranslateTransform3D(0, -0.92, 0));
            bodyXf.Children.Add(new RotateTransform3D(flyPitch));
            bodyXf.Children.Add(new RotateTransform3D(flyRoll));
            bodyXf.Children.Add(flyBob);
            body.Transform = bodyXf;
            root.Children.Add(body);

            // Pelvis + seamless hip caps
            body.Children.Add(Part(MakeEllipsoid(0.205, 0.130, 0.155, 14, 22, 0, 0.88, 0), redArmor));
            body.Children.Add(Part(MakeEllipsoid(0.210, 0.042, 0.156, 10, 20, 0, 0.94, 0), goldArmor));

            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            var lThigh = MakePivot(out lThighP, 0.134, 0.88, 0, new Vector3D(1, 0, 0), 6);
            var rThigh = MakePivot(out rThighP, -0.134, 0.88, 0, new Vector3D(1, 0, 0), 10);
            var lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 6);
            var rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 10);

            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.106, 0.106, 0.106, 10, 14), titanium));
                tp.Children.Add(Part(MakeLimb(0.118, 0.106, 0.088, 0.42, 1.06, 0.36, 22), goldArmor));
                tp.Children.Add(Part(MakeEllipsoid(0.086, 0.082, 0.095, 12, 16, 0, -0.41, 0.032), redArmor));
                tp.Children.Add(Part(MakeBox(0.068, 0.042, 0.035, 0, -0.37, 0.102), goldArmor));
            }
            AddSculptedBoot(lKneeP, 0.46, redArmor, redArmor, deepRed, 1.04, goldArmor, 0.24);
            AddSculptedBoot(rKneeP, 0.46, redArmor, redArmor, deepRed, 1.04, goldArmor, 0.24);
            // Blazing supersonic cyan + white-core boot jet cones firing straight behind boots!
            var lJetScale = new ScaleTransform3D(1, 1.0, 1);
            var rJetScale = new ScaleTransform3D(1, 1.0, 1);
            var lOuterJet = Part(MakeCone(0.078, 0.078, 0.68), cyanGlow);
            lOuterJet.Transform = new Transform3DGroup { Children = { lJetScale, Place(0, -0.46, 0.02, 180) } };
            var lCoreJet = Part(MakeCone(0.040, 0.040, 0.40), whiteCyan);
            lCoreJet.Transform = new Transform3DGroup { Children = { lJetScale, Place(0, -0.46, 0.02, 180) } };
            lKneeP.Children.Add(lOuterJet); lKneeP.Children.Add(lCoreJet);

            var rOuterJet = Part(MakeCone(0.078, 0.078, 0.68), cyanGlow);
            rOuterJet.Transform = new Transform3DGroup { Children = { rJetScale, Place(0, -0.46, 0.02, 180) } };
            var rCoreJet = Part(MakeCone(0.040, 0.040, 0.40), whiteCyan);
            rCoreJet.Transform = new Transform3DGroup { Children = { rJetScale, Place(0, -0.46, 0.02, 180) } };
            rKneeP.Children.Add(rOuterJet); rKneeP.Children.Add(rCoreJet);

            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            body.Children.Add(lThighP); body.Children.Add(rThighP);

            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 0);
            torsoG.Children.Add(Part(MakeHeroTorso(1.08), torsoMat));
            torsoG.Children.Add(Part(MakeEllipsoid(0.080, 0.080, 0.036, 12, 20, 0, 0.44, 0.205), titanium));
            torsoG.Children.Add(Part(MakeEllipsoid(0.064, 0.064, 0.032, 12, 20, 0, 0.44, 0.214), goldArmor));
            torsoG.Children.Add(Part(MakeEllipsoid(0.048, 0.048, 0.026, 12, 20, 0, 0.44, 0.228), whiteCyan));
            foreach (var sx in new[] { 1.0, -1.0 })
            {
                torsoG.Children.Add(Part(MakeEllipsoid(0.142, 0.112, 0.132, 12, 18, sx * 0.33, 0.50, 0.0), redArmor));
                torsoG.Children.Add(Part(MakeEllipsoid(0.128, 0.034, 0.118, 10, 16, sx * 0.34, 0.562, 0.0), goldArmor));
                torsoG.Children.Add(Part(MakeEllipsoid(0.090, 0.088, 0.090, 10, 14, sx * 0.32, 0.46, 0.0), titanium));
            }

            // Head pitched BACK (-66°) so Iron Man looks straight forward in flight!
            Model3DGroup headG;
            var headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0), -66);
            headG.Children.Add(Part(MakeLimb(0.092, 0.094, 0.106, 0.12, 1.0, 0.5, 16), titanium));
            headG.Children.Add(Part(MakeSculptedHead(0.98, 0.98, 1.00), helmetMat));
            headG.Children.Add(Part(MakeBox(0.058, 0.019, 0.022, 0.054, 0.216, 0.178), whiteCyan, Place(0, 0, 0, 0, 16, 10)));
            headG.Children.Add(Part(MakeBox(0.058, 0.019, 0.022, -0.054, 0.216, 0.178), whiteCyan, Place(0, 0, 0, 0, -16, -10)));
            torsoG.Children.Add(headG);

            // Swept-back aerodynamic flight arms with palm repulsor jets!
            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            var lArm = MakePivot(out lArmP, 0.34, 0.48, 0, new Vector3D(1, 0, 0), 22);
            var rArm = MakePivot(out rArmP, -0.34, 0.48, 0, new Vector3D(1, 0, 0), 24);
            var lElb = MakePivot(out lElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -10);
            var rElb = MakePivot(out rElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -12);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.094, 0.088, 0.072, 0.29, 1.04, 0.38, 18), goldArmor));
                ap.Children.Add(Part(MakeEllipsoid(0.068, 0.068, 0.068, 10, 14, 0, -0.29, 0), titanium));
            }
            for (int side = 0; side < 2; side++)
            {
                var ep = side == 0 ? lElbP : rElbP;
                ep.Children.Add(Part(MakeLimb(0.080, 0.078, 0.064, 0.26, 1.05, 0.32, 18), redArmor));
                AddFist(ep, -0.30, redArmor, 1.02, goldArmor);
                ep.Children.Add(Part(MakeEllipsoid(0.036, 0.036, 0.024, 8, 12, 0, -0.30, 0.070), whiteCyan));
                var palmJet = Part(MakeCone(0.042, 0.042, 0.36), cyanGlow);
                palmJet.Transform = new Transform3DGroup { Children = { side == 0 ? lJetScale : rJetScale, Place(0, -0.34, 0.02, 180) } };
                ep.Children.Add(palmJet);
            }
            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            body.Children.Add(torsoG);

            var hero = WrapViewport("Iron Man", root, widthPx: 98, heightPx: 42, fovDeg: 38.0, camDist: 6.4, lookY: 0.60, yawDeg: 66, pitchCam: 0.88);
            AddAnim(hero, flyBob, TranslateTransform3D.OffsetYProperty, a => 0.56 + 0.11 * Math.Sin(a), 1400, 0);
            AddAnim(hero, flyPitch, AxisAngleRotation3D.AngleProperty, a => 76 + 4 * Math.Cos(a), 1400, 0);
            AddAnim(hero, flyRoll, AxisAngleRotation3D.AngleProperty, a => 6 * Math.Sin(a), 1800, 0);
            AddAnim(hero, lThigh, AxisAngleRotation3D.AngleProperty, a => 6 + 4 * Math.Sin(a), 900, 0);
            AddAnim(hero, rThigh, AxisAngleRotation3D.AngleProperty, a => 10 - 4 * Math.Sin(a), 900, 0);
            AddAnim(hero, lArm, AxisAngleRotation3D.AngleProperty, a => 22 + 5 * Math.Cos(a), 1200, 0);
            AddAnim(hero, rArm, AxisAngleRotation3D.AngleProperty, a => 22 - 5 * Math.Cos(a), 1200, 0);
            AddAnim(hero, lJetScale, ScaleTransform3D.ScaleYProperty, a => 0.85 + 0.35 * Math.Sin(a) + 0.18 * Math.Sin(3 * a), 360, 0);
            AddAnim(hero, rJetScale, ScaleTransform3D.ScaleYProperty, a => 0.85 + 0.35 * Math.Cos(a) + 0.18 * Math.Cos(3 * a), 360, 1.4);
            return hero;
        }

        // =========================================================================
        // 2. SPIDER-MAN (Curved Comic Webbing, Muscle Shading, Web Shooters, Lenses)
        // =========================================================================
        public static Hero3D BuildSpiderMan()
        {
            var redSuit = MakeSolidMat("#D81A24", "#FFA4A4", 58);
            var blueSuit = MakeSolidMat("#10409E", "#75AAFF", 54);
            var blackTrim = MakeSolidMat("#10121A", "#505C72", 42);
            var metalTrim = MakeSolidMat("#B0B8C8", "#FFFFFF", 90);
            var whiteLens = MakeGlowMat("#FFFFFF");

            var redLimbTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#D81A24")), null, new Rect(0, 0, 512, 512));
                var web = new Pen(new SolidColorBrush(Color.FromArgb(140, 34, 6, 10)), 6.5);
                for (int x = 0; x <= 512; x += 128) dc.DrawLine(web, new Point(x, 0), new Point(x, 512));
                for (int y = 0; y <= 512; y += 128)
                    dc.DrawGeometry(null, web, Geometry.Parse(string.Format("M0,{0} Q64,{1} 128,{0} Q192,{1} 256,{0} Q320,{1} 384,{0} Q448,{1} 512,{0}", y, y + 18)));
                PaintMuscleShading(dc, 512, 512, 42);
            });
            var redWebMat = MakeMat(redLimbTex, "#FFA4A4", 56);

            var torsoTex = RenderTex(1024, 1024, dc =>
            {
                var red = new SolidColorBrush(Hex("#D81A24"));
                var blue = new SolidColorBrush(Hex("#10409E"));
                var web = new Pen(new SolidColorBrush(Color.FromArgb(148, 30, 5, 10)), 7.2);
                var blk = new SolidColorBrush(Hex("#11131A"));
                dc.DrawRectangle(blue, null, new Rect(0, 0, 1024, 1024));
                dc.DrawRectangle(red, null, new Rect(0, 0, 1024, 275));
                dc.DrawGeometry(red, null, Geometry.Parse("M330,235 L694,235 L645,525 L595,840 L429,840 L379,525 Z"));
                dc.DrawRectangle(red, new Pen(blk, 8), new Rect(0, 790, 1024, 110));
                // Radial curved comic web pattern fanning cleanly from chest center (512, 425)
                var cx = 512.0; var cy = 425.0;
                for (int i = 0; i < 12; i++)
                {
                    double a = i * 2 * Math.PI / 12;
                    dc.DrawLine(web, new Point(cx, cy), new Point(cx + 310 * Math.Cos(a), cy + 430 * Math.Sin(a)));
                }
                foreach (var r in new[] { 90, 165, 245, 330 })
                    dc.DrawEllipse(null, web, new Point(cx, cy), r * 0.78, r * 1.05);
                // Crisp blue side flanks over web overflow
                dc.DrawGeometry(blue, new Pen(blk, 8), Geometry.Parse("M260,252 L382,276 L432,790 L260,790 Z"));
                dc.DrawGeometry(blue, new Pen(blk, 8), Geometry.Parse("M764,252 L642,276 L592,790 L764,790 Z"));
                // Sculpted bold Chest Spider Emblem
                var sp = new Pen(blk, 14) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawEllipse(blk, null, new Point(512, 434), 24, 38);
                dc.DrawEllipse(blk, null, new Point(512, 384), 16, 16);
                dc.DrawGeometry(null, sp, Geometry.Parse(
                    "M490,398 L434,340 L410,280 M534,398 L590,340 L614,280 " +
                    "M488,414 L416,396 L390,350 M536,414 L608,396 L634,350 " +
                    "M488,434 L424,478 L412,540 M536,434 L600,478 L612,540 " +
                    "M496,456 L452,520 L446,585 M528,456 L572,520 L578,585"));
                // Classic rounded red back spider emblem
                dc.DrawEllipse(new SolidColorBrush(Hex("#E8222C")), null, new Point(0, 390), 46, 54);
                dc.DrawEllipse(new SolidColorBrush(Hex("#E8222C")), null, new Point(1024, 390), 46, 54);
                PaintMuscleShading(dc, 1024, 1024, 62);
            });
            var torsoMat = MakeMat(torsoTex, "#FFA0A0", 58);

            var headTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#D81A24")), null, new Rect(0, 0, 512, 512));
                var web = new Pen(new SolidColorBrush(Color.FromArgb(148, 30, 5, 10)), 5.8);
                double cx = 256, cy = 246;
                foreach (var r in new[] { 58, 118, 178, 240 })
                    dc.DrawEllipse(null, web, new Point(cx, cy), r, r * 0.90);
                for (int i = 0; i < 12; i++)
                {
                    double a = i * 2 * Math.PI / 12;
                    dc.DrawLine(web, new Point(cx, cy), new Point(cx + 320 * Math.Cos(a), cy + 290 * Math.Sin(a)));
                }
                PaintMuscleShading(dc, 512, 512, 36);
            });
            var headMat = MakeMat(headTex, "#FFB0B0", 58);

            var root = new Model3DGroup();
            root.Children.Add(MakeGroundShadow(0.32, 0.18));

            // TRUE PENDULUM WEB-SWING: pivot high above Spider-Man so the taut white web line stays locked to his fist!
            var swingRot = new AxisAngleRotation3D(new Vector3D(1, 0, 0), -12);
            var swingGroup = new Model3DGroup();
            var swingXf = new Transform3DGroup();
            swingXf.Children.Add(new TranslateTransform3D(0, -3.2, -0.55));
            swingXf.Children.Add(new RotateTransform3D(swingRot));
            swingXf.Children.Add(new TranslateTransform3D(0, 3.2, 0.55));
            swingGroup.Transform = swingXf;
            root.Children.Add(swingGroup);

            // Taut glowing white 3D web strand anchored cleanly inside the compact lane down to raised left fist!
            var webLine = Part(MakeLimb(0.016, 0.014, 0.016, 1.05, 1.0, 0.5, 8), MakeGlowMat("#F4F8FF"), Place(0.295, 2.86, 0.55, 8, 0, 0));
            swingGroup.Children.Add(webLine);

            var body = new Model3DGroup { Transform = new TranslateTransform3D(0, 0.22, 0) };
            swingGroup.Children.Add(body);

            body.Children.Add(Part(MakeEllipsoid(0.188, 0.118, 0.145, 12, 20, 0, 0.87, 0), redSuit));

            // Classic dynamic tucked swinging legs (left knee tucked high, right leg extended trailing!)
            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            var lThigh = MakePivot(out lThighP, 0.125, 0.87, 0, new Vector3D(1, 0, 0), -58);
            var rThigh = MakePivot(out rThighP, -0.125, 0.87, 0, new Vector3D(1, 0, 0), 22);
            var lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 82);
            var rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 34);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.098, 0.098, 0.098, 10, 14), blueSuit));
                tp.Children.Add(Part(MakeLimb(0.106, 0.098, 0.076, 0.42, 1.04, 0.36, 20), blueSuit));
                tp.Children.Add(Part(MakeEllipsoid(0.076, 0.072, 0.082, 10, 16, 0, -0.41, 0.022), redSuit));
            }
            AddSculptedBoot(lKneeP, 0.45, redWebMat, redWebMat, redSuit, 1.0, redSuit, 0.05);
            AddSculptedBoot(rKneeP, 0.45, redWebMat, redWebMat, redSuit, 1.0, redSuit, 0.05);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            body.Children.Add(lThighP); body.Children.Add(rThighP);

            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.91, 0, new Vector3D(1, 0, 0), 18);
            var torsoYawRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), -8);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYawRot));
            torsoG.Children.Add(Part(MakeHeroTorso(1.03, 0.96), torsoMat));
            torsoG.Children.Add(Part(MakeEllipsoid(0.112, 0.100, 0.102, 12, 18, 0.285, 0.49, 0.0), redSuit));
            torsoG.Children.Add(Part(MakeEllipsoid(0.112, 0.100, 0.102, 12, 18, -0.285, 0.49, 0.0), redSuit));

            // Sculpted masked head + angular sweeping white lenses!
            Model3DGroup headG;
            var headPitch = MakePivot(out headG, 0, 0.61, 0.01, new Vector3D(1, 0, 0), -18);
            headG.Children.Add(Part(MakeLimb(0.080, 0.080, 0.090, 0.11, 1.0, 0.5, 16), redSuit));
            headG.Children.Add(Part(MakeSculptedHead(0.96, 0.96, 0.98), headMat));
            headG.Children.Add(Part(MakeEllipsoid(0.062, 0.044, 0.024, 12, 16), blackTrim, Place(0.068, 0.215, 0.164, -8, 22, 27)));
            headG.Children.Add(Part(MakeEllipsoid(0.047, 0.032, 0.022, 12, 16), whiteLens, Place(0.068, 0.215, 0.173, -8, 22, 27)));
            headG.Children.Add(Part(MakeEllipsoid(0.062, 0.044, 0.024, 12, 16), blackTrim, Place(-0.068, 0.215, 0.164, -8, -22, -27)));
            headG.Children.Add(Part(MakeEllipsoid(0.047, 0.032, 0.022, 12, 16), whiteLens, Place(-0.068, 0.215, 0.173, -8, -22, -27)));
            torsoG.Children.Add(headG);

            // Left arm raised high gripping the taut web line; right arm balanced behind!
            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            var lArm = MakePivot(out lArmP, 0.295, 0.48, 0, new Vector3D(1, 0, 0), -148);
            var rArm = MakePivot(out rArmP, -0.295, 0.48, 0, new Vector3D(1, 0, 0), 34);
            var lElb = MakePivot(out lElbP, 0, -0.28, 0, new Vector3D(1, 0, 0), -12);
            var rElb = MakePivot(out rElbP, 0, -0.28, 0, new Vector3D(1, 0, 0), -46);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.082, 0.076, 0.062, 0.28, 1.02, 0.36, 18), blueSuit));
                ap.Children.Add(Part(MakeEllipsoid(0.060, 0.060, 0.060, 10, 14, 0, -0.28, 0), redSuit));
            }
            foreach (var ep in new[] { lElbP, rElbP })
            {
                ep.Children.Add(Part(MakeLimb(0.068, 0.064, 0.052, 0.25, 1.02, 0.30, 18), redWebMat));
                ep.Children.Add(Part(MakeLathe(new[] { new RingSpec(-0.20, 0.058, 0.060), new RingSpec(-0.23, 0.056, 0.058) }, 16, true, true), blackTrim));
                ep.Children.Add(Part(MakeBox(0.022, 0.020, 0.022, 0, -0.215, 0.054), metalTrim));
                AddFist(ep, -0.28, redSuit, 0.94);
            }
            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            body.Children.Add(torsoG);

            var hero = WrapViewport("Spider-Man", root, widthPx: 92, heightPx: 44, fovDeg: 40.0, camDist: 6.6, lookY: 1.00, yawDeg: 58, pitchCam: 1.15);
            AddAnim(hero, swingRot, AxisAngleRotation3D.AngleProperty, a => -16 * Math.Sin(a), 1150, 0);
            AddAnim(hero, lThigh, AxisAngleRotation3D.AngleProperty, a => -58 + 14 * Math.Cos(a), 1150, 0);
            AddAnim(hero, lKnee, AxisAngleRotation3D.AngleProperty, a => 82 - 14 * Math.Cos(a), 1150, 0);
            AddAnim(hero, rThigh, AxisAngleRotation3D.AngleProperty, a => 22 - 12 * Math.Cos(a), 1150, 0);
            AddAnim(hero, rKnee, AxisAngleRotation3D.AngleProperty, a => 34 + 14 * Math.Cos(a), 1150, 0);
            AddAnim(hero, rArm, AxisAngleRotation3D.AngleProperty, a => 34 + 14 * Math.Sin(a), 1150, 0);
            return hero;
        }

        // =========================================================================
        // 3. MOON KNIGHT (Faithful to Official MCU Reference: Weathered Stone Linen Wraps,
        //    Gold Sunburst-Crescent Chest Disc, Draped Cowl-Hood, Wrapped Mummy Mask w/
        //    Glowing Eyes, Medallion Waist Sash, Hieroglyph Thighs, Taupe Boots, Dark-Lined Cape!)
        // =========================================================================
        public static Hero3D BuildMoonKnight()
        {
            var linenBase = MakeSolidMat("#D2D2CA", "#F4F2EC", 28);
            var linenShadow = MakeSolidMat("#B6B5AC", "#DCDAD2", 24);
            var silverDisc = MakeSolidMat("#8E9298", "#E6ECF5", 82);
            var goldTrim = MakeSolidMat("#C9A452", "#FFF0B0", 112);
            var bronzeBuckle = MakeSolidMat("#9E7732", "#FFE69C", 96);
            var taupeBoot = MakeSolidMat("#8A8579", "#BEB8AC", 34);
            var taupeSole = MakeSolidMat("#5B574E", "#8E897E", 26);
            var capeOuter = MakeSolidMat("#E2E4DE", "#FFFFFF", 32);
            var capeInner = MakeSolidMat("#A4B0C2", "#DCE6F4", 26); // bright silver-slate inner lining so cape pops clearly on dark Dynamic Island!
            var glowEyes = MakeGlowMat("#FFFFFF");

            // Diagonal weathered linen bandage wrap texture for legs & upper arms
            var wrapTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#CFCFC7")), null, new Rect(0, 0, 512, 512));
                var seam = new Pen(new SolidColorBrush(Color.FromArgb(145, 118, 115, 106)), 6);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(120, 248, 246, 240)), 4);
                for (int y = -128; y <= 640; y += 56)
                {
                    dc.DrawLine(seam, new Point(0, y), new Point(512, y + 62));
                    dc.DrawLine(hi, new Point(0, y + 7), new Point(512, y + 69));
                }
                // Subtle Egyptian hieroglyphic accent strip down side
                var glyph = new Pen(new SolidColorBrush(Color.FromArgb(130, 105, 102, 94)), 3.5);
                dc.DrawLine(glyph, new Point(150, 90), new Point(150, 390));
                for (int gy = 110; gy <= 360; gy += 38)
                    dc.DrawEllipse(null, glyph, new Point(150, gy), 9, 10);
                PaintMuscleShading(dc, 512, 512, 48);
            });
            var wrapMat = MakeMat(wrapTex, "#E8E6DE", 32);

            // Diamond-woven Egyptian bandage bracer texture (exact match to MCU forearms!)
            var forearmTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#CFCFC7")), null, new Rect(0, 0, 512, 512));
                var criss = new Pen(new SolidColorBrush(Color.FromArgb(155, 120, 118, 110)), 7);
                for (int i = -512; i <= 1024; i += 64)
                {
                    dc.DrawLine(criss, new Point(i, 0), new Point(i + 512, 512));
                    dc.DrawLine(criss, new Point(i, 512), new Point(i + 512, 0));
                }
                PaintMuscleShading(dc, 512, 512, 44);
            });
            var forearmMat = MakeMat(forearmTex, "#EAE8E0", 34);

            // Iconic chest armor: weathered linen wraps + dark-silver circular moon disc +
            // brushed-gold C-ring + radiating sunburst armor ribs fanning over chest!
            var torsoTex = RenderTex(1024, 1024, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#D1D1C9")), null, new Rect(0, 0, 1024, 1024));
                var seam = new Pen(new SolidColorBrush(Color.FromArgb(145, 116, 113, 104)), 9);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(120, 250, 248, 242)), 5);
                var goldFill = new SolidColorBrush(Hex("#C9A452"));
                var goldPen = new Pen(new SolidColorBrush(Hex("#C9A452")), 12);
                var darkEdge = new Pen(new SolidColorBrush(Hex("#6C6960")), 6);

                // Diagonal mummy chest wraps
                for (int y = 40; y <= 960; y += 76)
                {
                    dc.DrawLine(seam, new Point(0, y), new Point(512, y + 62));
                    dc.DrawLine(seam, new Point(1024, y), new Point(512, y + 62));
                    dc.DrawLine(hi, new Point(0, y + 9), new Point(512, y + 71));
                    dc.DrawLine(hi, new Point(1024, y + 9), new Point(512, y + 71));
                }

                // Radiating gold Egyptian sunburst rays from chest moon disc (512, 315)
                var cx = 512.0; var cy = 315.0;
                double[] rayDeg = { -152, -130, -108, -82, -55, -28, 28, 55, 82, 108, 130, 152 };
                foreach (var deg in rayDeg)
                {
                    double a = deg * Math.PI / 180.0;
                    dc.DrawLine(darkEdge, new Point(cx + 80 * Math.Cos(a), cy + 80 * Math.Sin(a)), new Point(cx + 220 * Math.Cos(a), cy + 205 * Math.Sin(a)));
                    dc.DrawLine(goldPen, new Point(cx + 84 * Math.Cos(a), cy + 84 * Math.Sin(a)), new Point(cx + 165 * Math.Cos(a), cy + 155 * Math.Sin(a)));
                }
                // Center vertical gold chest rib strap down sternum
                dc.DrawGeometry(goldFill, darkEdge, Geometry.Parse("M478,402 L546,402 L532,630 L512,670 L492,630 Z"));
                dc.DrawLine(darkEdge, new Point(512, 405), new Point(512, 650));

                // Central dark-silver moon disc + thick gold crescent collar!
                dc.DrawEllipse(new SolidColorBrush(Hex("#868B92")), darkEdge, new Point(cx, cy), 84, 84);
                dc.DrawEllipse(new SolidColorBrush(Hex("#6C7178")), null, new Point(cx + 10, cy - 10), 60, 60);
                var cGold = Geometry.Parse("M456,246 A86,86 0 1 0 568,246 A66,68 0 1 1 456,246 Z");
                dc.DrawGeometry(goldFill, darkEdge, cGold);

                // Shoulder gold tabs
                dc.DrawRectangle(goldFill, darkEdge, new Rect(280, 118, 86, 26));
                dc.DrawRectangle(goldFill, darkEdge, new Rect(658, 118, 86, 26));
                PaintMuscleShading(dc, 1024, 1024, 58);
            });
            var torsoMat = MakeMat(torsoTex, "#EBE9E0", 42);

            // Wrapped MCU Moon Knight mummy-mask face (diagonal linen wraps across nose/jaw,
            // shadowed eye recesses, bright glowing white eyes, subtle forehead crescent!)
            var mkMaskTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#C9C9C0")), null, new Rect(0, 0, 512, 512));
                var seam = new Pen(new SolidColorBrush(Color.FromArgb(165, 92, 90, 82)), 7);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(130, 248, 246, 240)), 4.5);
                // Diagonal mummy bandage wraps across entire mask
                for (int y = 0; y <= 540; y += 44)
                {
                    dc.DrawLine(seam, new Point(0, y), new Point(256, y + 32));
                    dc.DrawLine(seam, new Point(512, y), new Point(256, y + 32));
                    dc.DrawLine(hi, new Point(0, y + 6), new Point(256, y + 38));
                    dc.DrawLine(hi, new Point(512, y + 6), new Point(256, y + 38));
                }
                // Subtle shadow recesses around eye sockets + fierce slanted glowing white eyes!
                var eyeShade = new SolidColorBrush(Color.FromArgb(190, 38, 42, 50));
                dc.DrawGeometry(eyeShade, null, Geometry.Parse("M170,218 L244,244 L236,274 L168,256 Z"));
                dc.DrawGeometry(eyeShade, null, Geometry.Parse("M342,218 L268,244 L276,274 L344,256 Z"));
                dc.DrawGeometry(new SolidColorBrush(Hex("#FFFFFF")), null, Geometry.Parse("M188,236 L232,250 L226,264 L188,254 Z"));
                dc.DrawGeometry(new SolidColorBrush(Hex("#FFFFFF")), null, Geometry.Parse("M324,236 L280,250 L286,264 L324,254 Z"));
                // Sculpted nose wrap bridge shadow
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(110, 70, 68, 62)), 8), new Point(256, 240), new Point(256, 330));
                // Embossed silver forehead crescent badge
                dc.DrawGeometry(new SolidColorBrush(Hex("#9EA2A8")), new Pen(new SolidColorBrush(Hex("#6C7076")), 4),
                    Geometry.Parse("M230,152 A32,32 0 1 0 282,152 A23,24 0 1 1 230,152 Z"));
                // Deep dark vertical shadow bands framing left/right sides inside the draped hood!
                var sideDark = new LinearGradientBrush(Color.FromArgb(200, 22, 24, 30), Color.FromArgb(0, 22, 24, 30), 0);
                dc.DrawRectangle(sideDark, null, new Rect(136, 80, 48, 360));
                var sideDarkR = new LinearGradientBrush(Color.FromArgb(0, 22, 24, 30), Color.FromArgb(200, 22, 24, 30), 0);
                dc.DrawRectangle(sideDarkR, null, new Rect(328, 80, 48, 360));
            });
            var mkMaskMat = MakeMat(mkMaskTex, "#ECEAE4", 36);

            var root = new Model3DGroup();
            root.Children.Add(MakeGroundShadow(0.42, 0.22));
            // Heroic Moon Knight FLYING / GLIDING tilted forward (+54°), tight above the music line!
            var flyBob = new TranslateTransform3D(0, 0.66, 0.04);
            var flyPitch = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 54);
            var flyRoll = new AxisAngleRotation3D(new Vector3D(0, 0, 1), 0);
            var body = new Model3DGroup();
            var bodyXf = new Transform3DGroup();
            bodyXf.Children.Add(new TranslateTransform3D(0, -0.92, 0));
            bodyXf.Children.Add(new RotateTransform3D(flyPitch));
            bodyXf.Children.Add(new RotateTransform3D(flyRoll));
            bodyXf.Children.Add(flyBob);
            body.Transform = bodyXf;
            root.Children.Add(body);

            // Pelvis (wrapped linen + draped sash)
            body.Children.Add(Part(MakeEllipsoid(0.202, 0.130, 0.155, 14, 20, 0, 0.88, 0), wrapMat));

            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            var lThigh = MakePivot(out lThighP, 0.134, 0.88, 0, new Vector3D(1, 0, 0), -28);
            var rThigh = MakePivot(out rThighP, -0.134, 0.88, 0, new Vector3D(1, 0, 0), 16);
            var lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 46);
            var rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 18);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.104, 0.104, 0.104, 10, 14), linenShadow));
                tp.Children.Add(Part(MakeLimb(0.116, 0.106, 0.086, 0.42, 1.05, 0.36, 22), wrapMat));
                // Ribbed wrapped knee pad + gold crescent side rivet!
                tp.Children.Add(Part(MakeEllipsoid(0.086, 0.080, 0.095, 12, 16, 0, -0.41, 0.032), linenBase));
                tp.Children.Add(Part(MakeBox(0.022, 0.056, 0.032, 0.074, -0.41, 0.024), goldTrim));
                tp.Children.Add(Part(MakeBox(0.022, 0.056, 0.032, -0.074, -0.41, 0.024), goldTrim));
            }
            // Iconic warm taupe-grey tactical boots from official MCU render!
            AddSculptedBoot(lKneeP, 0.46, wrapMat, taupeBoot, taupeSole, 1.05, taupeBoot, 0.16);
            AddSculptedBoot(rKneeP, 0.46, wrapMat, taupeBoot, taupeSole, 1.05, taupeBoot, 0.16);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            body.Children.Add(lThighP); body.Children.Add(rThighP);

            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 4);
            var torsoYawRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYawRot));
            torsoG.Children.Add(Part(MakeHeroTorso(1.07, 0.98), torsoMat));

            // 3D Raised circular dark-silver Moon Disc + Gold Crescent ring right on chest!
            torsoG.Children.Add(Part(MakeEllipsoid(0.082, 0.082, 0.024, 14, 22, 0, 0.43, 0.214), silverDisc));
            torsoG.Children.Add(Part(MakeCrescent(0.094, 0.058, 0.044, 0.026, 22), goldTrim, Place(0, 0.43, 0.222, 0, 0, 90)));

            // Draped warm-ivory waist sash + thin gold belt + round bronze medallion buckle + front tabard!
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.115, 0.208, 0.156), new RingSpec(0.005, 0.218, 0.164) }, 24, true, true), linenBase));
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.098, 0.214, 0.162), new RingSpec(0.068, 0.216, 0.163) }, 24, true, true), goldTrim));
            torsoG.Children.Add(Part(MakeEllipsoid(0.050, 0.050, 0.026, 12, 18, 0, 0.080, 0.172), bronzeBuckle));
            torsoG.Children.Add(Part(MakeEllipsoid(0.036, 0.036, 0.022, 10, 16, 0, 0.080, 0.180), goldTrim));
            // Long draped front loincloth tabard
            torsoG.Children.Add(Part(MakeCurvedSheet(6, 4, (u, v) => new Point3D((u - 0.5) * (0.145 + 0.03 * v), 0.03 - 0.42 * v, 0.164 + 0.018 * Math.Sin(v * Math.PI) + 0.012 * Math.Cos(u * 3 * Math.PI) * v)), linenBase, null, linenShadow));

            // Dramatic Draped Moon Knight Cape flared wide behind him in flight!
            Model3DGroup capeP;
            var capeSwing = MakePivot(out capeP, 0, 0.58, -0.12, new Vector3D(1, 0, 0), 28);
            var capeMesh = MakeCurvedSheet(12, 14, (u, v) =>
            {
                double s = u - 0.5;
                double halfW = 0.30 + 0.52 * Math.Pow(v, 0.70);
                double x = s * 2.0 * halfW;
                double notch = 0.13 * Math.Sin(Math.Abs(s) * Math.PI * 1.4) * Math.Pow(v, 1.8);
                double y = -1.32 * v + notch;
                double z = -0.12 * v - 0.44 * Math.Pow(v, 1.32) + 0.08 * Math.Cos(u * 4.0 * Math.PI) * v;
                return new Point3D(x, y, z);
            });
            capeP.Children.Add(Part(capeMesh, capeOuter, null, capeInner));
            torsoG.Children.Add(capeP);

            // Draped linen shoulders merging cleanly into cape + subtle gold shoulder tab
            foreach (var sx in new[] { 1.0, -1.0 })
            {
                torsoG.Children.Add(Part(MakeEllipsoid(0.144, 0.108, 0.130, 12, 18, sx * 0.32, 0.50, 0.0), linenBase));
                torsoG.Children.Add(Part(MakeBox(0.088, 0.022, 0.082, sx * 0.31, 0.57, 0.0), goldTrim));
            }

            // Faithful Draped Cowl-Hood hugging the wrapped mummy mask, head pitched back looking forward in flight!
            Model3DGroup headG;
            var headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0), -44);
            headG.Children.Add(Part(MakeLimb(0.094, 0.100, 0.116, 0.13, 1.0, 0.5, 18), wrapMat));
            // Wrapped mask inner head
            headG.Children.Add(Part(MakeSculptedHead(0.95, 0.96, 0.97), mkMaskMat));
            // Glowing crisp white fierce eyes gleaming out from the mask recesses
            headG.Children.Add(Part(MakeBox(0.048, 0.018, 0.020, 0.048, 0.208, 0.186), glowEyes, Place(0, 0, 0, 0, 16, 12)));
            headG.Children.Add(Part(MakeBox(0.048, 0.018, 0.020, -0.048, 0.208, 0.186), glowEyes, Place(0, 0, 0, 0, -16, -12)));
            // Draped hood shell curving smoothly over top, back, and sides — hugs skull tightly with zero flat fin!
            var hoodOuter = MakeCurvedSheet(14, 20, (u, v) =>
            {
                double ang = (u - 0.5) * 1.24 * Math.PI;
                double y = 0.408 - 0.44 * v - 0.04 * (1 - Math.Cos(ang)) * (1 - v);
                double dome = Math.Sin(Math.Min(1.0, v * 1.05 + 0.04) * Math.PI * 0.52);
                double rX = 0.03 + 0.165 * dome;
                double rZ = 0.05 + 0.165 * dome;
                double browFwd = 0.048 * Math.Pow(Math.Abs(u - 0.5) * 2.0, 1.8) * Math.Sin(v * Math.PI * 0.9);
                double x = rX * Math.Sin(ang);
                double z = -rZ * Math.Cos(ang) + browFwd - 0.04 * Math.Pow(1.0 - v, 1.4);
                if (v > 0.72) { double fl = (v - 0.72) / 0.28; x *= 1.0 + 0.34 * fl; z *= 1.0 + 0.22 * fl; }
                return new Point3D(x, y, z);
            });
            headG.Children.Add(Part(hoodOuter, capeInner, null, capeOuter));
            // Smooth cowl arch rounding across forehead
            headG.Children.Add(Part(MakeEllipsoid(0.145, 0.046, 0.105, 12, 20, 0, 0.342, 0.052), capeOuter));
            torsoG.Children.Add(headG);

            // Swept-back gliding arms
            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            var lArm = MakePivot(out lArmP, 0.335, 0.48, 0, new Vector3D(1, 0, 0), 26);
            var rArm = MakePivot(out rArmP, -0.335, 0.48, 0, new Vector3D(1, 0, 0), 28);
            var lElb = MakePivot(out lElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -18);
            var rElb = MakePivot(out rElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -20);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.094, 0.088, 0.072, 0.29, 1.03, 0.36, 18), wrapMat));
                ap.Children.Add(Part(MakeEllipsoid(0.068, 0.068, 0.068, 10, 14, 0, -0.29, 0), linenShadow));
                ap.Children.Add(Part(MakeBox(0.030, 0.052, 0.048, 0.066, -0.29, 0), goldTrim));
            }
            for (int side = 0; side < 2; side++)
            {
                var ep = side == 0 ? lElbP : rElbP;
                ep.Children.Add(Part(MakeLimb(0.080, 0.076, 0.062, 0.26, 1.04, 0.32, 18), forearmMat));
                ep.Children.Add(Part(MakeLathe(new[] { new RingSpec(-0.20, 0.070, 0.072), new RingSpec(-0.24, 0.066, 0.068) }, 18, true, true), goldTrim));
                AddFist(ep, -0.30, linenBase, 1.0, linenShadow);
            }
            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            body.Children.Add(torsoG);

            var hero = WrapViewport("Moon Knight", root, widthPx: 102, heightPx: 44, fovDeg: 40.0, camDist: 6.6, lookY: 0.72, yawDeg: 58, pitchCam: 0.96);
            AddAnim(hero, flyBob, TranslateTransform3D.OffsetYProperty, a => 0.66 + 0.12 * Math.Sin(a), 1600, 0);
            AddAnim(hero, flyPitch, AxisAngleRotation3D.AngleProperty, a => 54 + 5 * Math.Cos(a), 1600, 0);
            AddAnim(hero, flyRoll, AxisAngleRotation3D.AngleProperty, a => 5 * Math.Sin(a), 2000, 0);
            AddAnim(hero, lThigh, AxisAngleRotation3D.AngleProperty, a => -28 + 6 * Math.Sin(a), 1200, 0);
            AddAnim(hero, rThigh, AxisAngleRotation3D.AngleProperty, a => 16 - 6 * Math.Sin(a), 1200, 0);
            AddAnim(hero, lArm, AxisAngleRotation3D.AngleProperty, a => 26 + 6 * Math.Cos(a), 1300, 0);
            AddAnim(hero, rArm, AxisAngleRotation3D.AngleProperty, a => 28 - 6 * Math.Cos(a), 1300, 0);
            AddAnim(hero, capeSwing, AxisAngleRotation3D.AngleProperty, a => 30 + 10 * Math.Sin(a) + 4 * Math.Cos(2 * a), 820, 0);
            return hero;
        }

        // =========================================================================
        // 4. BATMAN (Arkham Tactical Batsuit, Raised 3D Bat Logo, Gold Belt, Cowl & Cape)
        // =========================================================================
        public static Hero3D BuildBatman()
        {
            var greySuit = MakeSolidMat("#5F6C82", "#B2C2DA", 42);
            var darkCharcoal = MakeSolidMat("#1C2330", "#829AC2", 68);
            var capeOuter = MakeSolidMat("#222E46", "#8CB4EA", 44);
            var capeInner = MakeSolidMat("#30405E", "#6C8CC0", 28);
            var goldBelt = MakeSolidMat("#EAC046", "#FFF5B8", 108);
            var skinMat = MakeSolidMat("#E0B08E", "#FFD8BE", 22);
            var whiteEye = MakeGlowMat("#FFFFFF");

            var torsoTex = RenderTex(1024, 1024, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#5F6C82")), null, new Rect(0, 0, 1024, 1024));
                var blk = new SolidColorBrush(Hex("#0F131C"));
                var seam = new Pen(new SolidColorBrush(Hex("#2C3648")), 7.5);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(65, 220, 232, 255)), 4);
                // Arkham segmented chest & ab armor seams
                dc.DrawGeometry(null, seam, Geometry.Parse("M332,235 L512,320 L692,235 M382,495 L642,495 M395,615 L629,615 M410,730 L614,730 M512,435 L512,825"));
                dc.DrawGeometry(null, hi, Geometry.Parse("M340,226 L512,310 L684,226"));
                // Collar shoulder cape clasp
                dc.DrawRectangle(blk, null, new Rect(0, 0, 1024, 148));
                // Bold crisp Bat Emblem across chest
                var bat = Geometry.Parse(
                    "M512,270 L528,298 L548,278 L556,318 Q620,295 690,275 Q656,328 668,370 Q620,360 596,400 Q564,380 544,418 Q524,398 512,446 " +
                    "Q500,398 480,418 Q460,380 428,400 Q404,360 356,370 Q368,328 334,275 Q404,295 468,318 L476,278 L496,298 Z");
                dc.DrawGeometry(blk, new Pen(new SolidColorBrush(Hex("#2B3446")), 3), bat);
                // Tactical trunks at bottom
                dc.DrawRectangle(blk, null, new Rect(0, 842, 1024, 182));
                PaintMuscleShading(dc, 1024, 1024, 65);
            });
            var torsoMat = MakeMat(torsoTex, "#AEBED6", 46);

            var headTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#1C2330")), null, new Rect(0, 0, 512, 512));
                var jaw = Geometry.Parse("M174,284 L338,284 L322,402 Q256,456 190,402 Z");
                dc.DrawGeometry(new SolidColorBrush(Hex("#E0B08E")), new Pen(new SolidColorBrush(Hex("#0C1018")), 6), jaw);
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#7A4836")), 8), new Point(214, 356), new Point(298, 356));
                // Subtle brow scowl lines
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#0D121A")), 6), new Point(185, 224), new Point(256, 250));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#0D121A")), 6), new Point(327, 224), new Point(256, 250));
            });
            var headMat = MakeMat(headTex, "#88A0C8", 68);

            var root = new Model3DGroup();
            root.Children.Add(MakeGroundShadow(0.36, 0.26));
            var bob = new TranslateTransform3D(0, 0, 0);
            var body = new Model3DGroup { Transform = bob };
            root.Children.Add(body);

            body.Children.Add(Part(MakeEllipsoid(0.205, 0.130, 0.155, 14, 20, 0, 0.88, 0), darkCharcoal));

            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            var lThigh = MakePivot(out lThighP, 0.134, 0.88, 0, new Vector3D(1, 0, 0), -10);
            var rThigh = MakePivot(out rThighP, -0.134, 0.88, 0, new Vector3D(1, 0, 0), 8);
            var lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 10);
            var rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 6);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.106, 0.106, 0.106, 10, 14), darkCharcoal));
                tp.Children.Add(Part(MakeLimb(0.118, 0.108, 0.088, 0.42, 1.05, 0.36, 22), greySuit));
                tp.Children.Add(Part(MakeEllipsoid(0.086, 0.082, 0.095, 12, 16, 0, -0.41, 0.032), darkCharcoal));
            }
            AddSculptedBoot(lKneeP, 0.46, darkCharcoal, darkCharcoal, MakeSolidMat("#0E121A", "#50607A", 50), 1.06, darkCharcoal, 0.14);
            AddSculptedBoot(rKneeP, 0.46, darkCharcoal, darkCharcoal, MakeSolidMat("#0E121A", "#50607A", 50), 1.06, darkCharcoal, 0.14);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            body.Children.Add(lThighP); body.Children.Add(rThighP);

            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 5);
            var torsoYawRot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYawRot));
            torsoG.Children.Add(Part(MakeHeroTorso(1.10, 1.00), torsoMat));

            // 3D Sculpted Gold Utility Belt with 10 pouches!
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.090, 0.210, 0.158), new RingSpec(0.015, 0.216, 0.164) }, 26, true, true), goldBelt));
            for (int i = 0; i < 10; i++)
            {
                double a = i * Math.PI / 5.0;
                torsoG.Children.Add(Part(MakeBox(i == 0 ? 0.092 : 0.052, 0.084, 0.050), goldBelt, Place(0.218 * Math.Sin(a), 0.052, 0.166 * Math.Cos(a), 0, a * 180 / Math.PI, 0)));
            }

            // Dramatic Scalloped 3D Bat Cape streaming back in full sprint!
            Model3DGroup capeP;
            var capeSwing = MakePivot(out capeP, 0, 0.58, -0.13, new Vector3D(1, 0, 0), 48);
            var capeMesh = MakeCurvedSheet(12, 16, (u, v) =>
            {
                double s = u - 0.5;
                double halfW = 0.25 + 0.43 * Math.Pow(v, 0.74);
                double x = s * 2.0 * halfW;
                double scallop = 0.16 * Math.Abs(Math.Sin(u * 5.0 * Math.PI)) * Math.Pow(v, 1.9);
                double y = -1.26 * v + scallop;
                double z = -0.10 * v - 0.40 * Math.Pow(v, 1.32) + 0.072 * Math.Cos(u * 5.0 * Math.PI) * v;
                return new Point3D(x, y, z);
            });
            capeP.Children.Add(Part(capeMesh, capeOuter, null, capeInner));
            torsoG.Children.Add(capeP);

            foreach (var sx in new[] { 1.0, -1.0 })
                torsoG.Children.Add(Part(MakeEllipsoid(0.142, 0.106, 0.128, 12, 18, sx * 0.33, 0.50, 0.0), darkCharcoal));

            // Sculpted Cowl + tall sharp swept-back Bat Ears + glowing white comic eyes!
            Model3DGroup headG;
            var headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0));
            headG.Children.Add(Part(MakeLimb(0.092, 0.100, 0.118, 0.12, 1.0, 0.5, 16), darkCharcoal));
            headG.Children.Add(Part(MakeSculptedHead(0.98, 0.96, 1.00), headMat));
            // Subtle nose ridge
            headG.Children.Add(Part(MakeBox(0.028, 0.068, 0.036, 0, 0.184, 0.174), darkCharcoal));
            headG.Children.Add(Part(MakeEllipsoid(0.078, 0.064, 0.064, 10, 14, 0, 0.108, 0.108), skinMat));
            headG.Children.Add(Part(MakeBox(0.056, 0.022, 0.022, 0.054, 0.222, 0.174), whiteEye, Place(0, 0, 0, 0, 16, 16)));
            headG.Children.Add(Part(MakeBox(0.056, 0.022, 0.022, -0.054, 0.222, 0.174), whiteEye, Place(0, 0, 0, 0, -16, -16)));
            headG.Children.Add(Part(MakeCone(0.040, 0.058, 0.235, 0.015, -0.044, 12), darkCharcoal, Place(0.092, 0.34, -0.018)));
            headG.Children.Add(Part(MakeCone(0.040, 0.058, 0.235, -0.015, -0.044, 12), darkCharcoal, Place(-0.092, 0.34, -0.018)));
            torsoG.Children.Add(headG);

            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            var lArm = MakePivot(out lArmP, 0.34, 0.48, 0, new Vector3D(1, 0, 0), 8);
            var rArm = MakePivot(out rArmP, -0.34, 0.48, 0, new Vector3D(1, 0, 0), -10);
            var lElb = MakePivot(out lElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -22);
            var rElb = MakePivot(out rElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -26);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.096, 0.090, 0.074, 0.29, 1.04, 0.38, 18), greySuit));
                ap.Children.Add(Part(MakeEllipsoid(0.068, 0.068, 0.068, 10, 14, 0, -0.29, 0), darkCharcoal));
            }
            for (int side = 0; side < 2; side++)
            {
                var ep = side == 0 ? lElbP : rElbP;
                double dir = side == 0 ? 1 : -1;
                ep.Children.Add(Part(MakeLimb(0.082, 0.078, 0.064, 0.26, 1.05, 0.32, 18), darkCharcoal));
                AddFist(ep, -0.30, darkCharcoal, 1.04);
                foreach (var fy in new[] { -0.065, -0.135, -0.205 })
                    ep.Children.Add(Part(MakeCone(0.019, 0.012, 0.088, dir * 0.022, -0.042, 8), darkCharcoal, Place(dir * 0.068, fy, -0.03, -65, 0, -dir * 65)));
            }
            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            body.Children.Add(torsoG);

            var hero = WrapViewport("Batman", root, widthPx: 96, heightPx: 44, fovDeg: 40.0, camDist: 6.5, lookY: 0.88, yawDeg: 58, pitchCam: 1.06);
            // Full aggressive Arkham sprint along the music line!
            BindWalk(hero, bob, torsoPitch, torsoYawRot, headPitch, lThigh, lKnee, rThigh, rKnee,
                lArm, lElb, rArm, rElb, stepMs: 460, thighSwing: 44, kneeMax: 84, armSwing: 48,
                elbowBase: -74, elbowSwing: 26, baseLean: 22, bobAmp: 0.055, twistAmp: 13);
            AddAnim(hero, capeSwing, AxisAngleRotation3D.AngleProperty, a => 50 + 12 * Math.Sin(a) + 6 * Math.Cos(2 * a), 620, 0);
            return hero;
        }

        // Helper: 3D jagged lightning bolt stretching along +Z from (0,0,0) to (0,0,length)
        static Model3DGroup MakeLightningBolt(double length, double thickness, Material mat)
        {
            var g = new Model3DGroup();
            double[] xs = { 0.0, 0.05, -0.06, 0.04, -0.04, 0.0 };
            double[] ys = { 0.0, 0.07, -0.05, 0.06, -0.03, 0.0 };
            int segs = xs.Length - 1;
            for (int i = 0; i < segs; i++)
            {
                double z0 = length * i / segs;
                double z1 = length * (i + 1) / segs;
                double dx = xs[i + 1] - xs[i];
                double dy = ys[i + 1] - ys[i];
                double dz = z1 - z0;
                double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                double yaw = Math.Atan2(dx, dz) * 180.0 / Math.PI;
                double pitch = -Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)) * 180.0 / Math.PI;
                g.Children.Add(Part(MakeBox(thickness, thickness, len + 0.02, 0, 0, len / 2.0), mat,
                    Place(xs[i], ys[i], z0, pitch, yaw, 0)));
            }
            return g;
        }

        // Iconic DOCTOR DOOM (brushed steel Latverian armor, iron mask w/ grill, draped emerald hood & cloak,
        // twin gold chest clasps, emerald tunic tabard, glowing green sorcery palm blast!)
        static Model3DGroup MakeDoctorDoom(double scale, out ScaleTransform3D doomBlastScale,
            out TranslateTransform3D slide, out TranslateTransform3D hop, out AxisAngleRotation3D lean, out AxisAngleRotation3D torsoYaw,
            out AxisAngleRotation3D lThigh, out AxisAngleRotation3D lKnee, out AxisAngleRotation3D rThigh, out AxisAngleRotation3D rKnee,
            out AxisAngleRotation3D rArm, out AxisAngleRotation3D rElb, out AxisAngleRotation3D lArm, out AxisAngleRotation3D lElb,
            out AxisAngleRotation3D headPitch)
        {
            var ironPlate = MakeSolidMat("#8E99A8", "#FFFFFF", 136);
            var ironDark = MakeSolidMat("#586372", "#DCE6F2", 108);
            var emeraldOuter = MakeSolidMat("#0E6638", "#5AE08E", 34);
            var emeraldInner = MakeSolidMat("#083E22", "#34A862", 22);
            var goldClasp = MakeSolidMat("#E0B23C", "#FFF6B8", 122);
            var leather = MakeSolidMat("#2F241E", "#7A6050", 28);
            var magicGreen = MakeGlowMat("#3AFF7A");
            var magicCore = MakeGlowMat("#EEFFF2");

            // Brushed Latverian steel cuirass under emerald tunic strapwork
            var doomTorsoTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#0E6638")), null, new Rect(0, 0, 512, 512));
                var seam = new Pen(new SolidColorBrush(Hex("#07361E")), 6);
                var gold = new SolidColorBrush(Hex("#E0B23C"));
                // Exposed silver chest/rib plates visible inside emerald tunic vest
                dc.DrawRectangle(new SolidColorBrush(Hex("#8692A2")), seam, new Rect(176, 138, 160, 128));
                dc.DrawGeometry(new SolidColorBrush(Hex("#6D7888")), seam, Geometry.Parse("M192,266 L320,266 L306,395 L206,395 Z"));
                // Armored horizontal plate seams
                dc.DrawLine(seam, new Point(196, 310), new Point(316, 310));
                dc.DrawLine(seam, new Point(202, 355), new Point(310, 355));
                // Emerald diagonal cloak lapels & gold chain border
                dc.DrawGeometry(new SolidColorBrush(Hex("#0E6638")), seam, Geometry.Parse("M110,60 L204,132 L182,420 L110,420 Z"));
                dc.DrawGeometry(new SolidColorBrush(Hex("#0E6638")), seam, Geometry.Parse("M402,60 L308,132 L330,420 L402,420 Z"));
                dc.DrawLine(new Pen(gold, 6), new Point(190, 148), new Point(322, 148));
                PaintMuscleShading(dc, 512, 512, 56);
            });
            var doomTorsoMat = MakeMat(doomTorsoTex, "#D0E0EE", 92);

            // Classic Iron Doom Mask (high-contrast 512px -> 128px): riveted steel faceplate, angular brow/cheek bevels,
            // deep shadowed eye sockets with piercing white-green eyes, unmistakable iron mouth-grill!
            var doomMaskTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#9BA6B4")), null, new Rect(0, 0, 512, 512));
                var darkSteel = new SolidColorBrush(Hex("#6B7582"));
                var cavity = new SolidColorBrush(Hex("#0C1210"));
                var seam = new Pen(new SolidColorBrush(Hex("#252D34")), 7);
                var highlight = new Pen(new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), 5);
                // Brushed cheek & temple angular steel planes
                dc.DrawGeometry(darkSteel, seam, Geometry.Parse("M148,195 L202,250 L190,348 L140,318 Z"));
                dc.DrawGeometry(darkSteel, seam, Geometry.Parse("M364,195 L310,250 L322,348 L372,318 Z"));
                dc.DrawLine(highlight, new Point(256, 150), new Point(256, 272)); // crisp nose ridge highlight
                // Deep dark emerald shadow cast inside hood around mask perimeter
                var sdL = new LinearGradientBrush(Color.FromArgb(225, 6, 36, 20), Color.FromArgb(0, 6, 36, 20), 0);
                dc.DrawRectangle(sdL, null, new Rect(0, 0, 168, 512));
                var sdR = new LinearGradientBrush(Color.FromArgb(0, 6, 36, 20), Color.FromArgb(225, 6, 36, 20), 0);
                dc.DrawRectangle(sdR, null, new Rect(344, 0, 168, 512));
                // Sculpted menacing iron brow plate overhanging eye recesses
                dc.DrawGeometry(new SolidColorBrush(Hex("#7C8794")), seam, Geometry.Parse("M164,162 L256,192 L348,162 L340,204 L256,228 L172,204 Z"));
                // Deep black recessed eye sockets + razor-sharp glowing white-emerald slits
                dc.DrawGeometry(cavity, seam, Geometry.Parse("M170,210 L242,232 L236,262 L168,246 Z"));
                dc.DrawGeometry(cavity, seam, Geometry.Parse("M342,210 L270,232 L276,262 L344,246 Z"));
                dc.DrawGeometry(new SolidColorBrush(Hex("#E8FFF0")), null, Geometry.Parse("M184,226 L232,238 L228,250 L184,240 Z"));
                dc.DrawGeometry(new SolidColorBrush(Hex("#E8FFF0")), null, Geometry.Parse("M328,226 L280,238 L284,250 L328,240 Z"));
                // Iconic heavy riveted rectangular iron mouth-grill!
                dc.DrawRectangle(cavity, new Pen(new SolidColorBrush(Hex("#353F48")), 10), new Rect(188, 304, 136, 72));
                var barPen = new Pen(new SolidColorBrush(Hex("#A4B0BE")), 9);
                for (int gx = 208; gx <= 304; gx += 24) dc.DrawLine(barPen, new Point(gx, 304), new Point(gx, 376));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#46505A")), 6), new Point(188, 340), new Point(324, 340));
                // Cheek & brow steel rivets
                var riv = new SolidColorBrush(Hex("#3A424C"));
                foreach (var pt in new[] { new Point(176, 306), new Point(336, 306), new Point(176, 368), new Point(336, 368), new Point(256, 174) })
                    dc.DrawEllipse(riv, null, pt, 8, 8);
            });
            var doomMaskMat = MakeMat(doomMaskTex, "#FFFFFF", 142);

            var root = new Model3DGroup();
            slide = new TranslateTransform3D(0, 0, 0);
            hop = new TranslateTransform3D(0, 0, 0);
            lean = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 6);
            var xf = new Transform3DGroup();
            xf.Children.Add(new ScaleTransform3D(scale, scale, scale));
            xf.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180))); // face Thor (-Z)
            xf.Children.Add(new RotateTransform3D(lean));
            xf.Children.Add(hop);
            xf.Children.Add(slide);
            root.Transform = xf;

            root.Children.Add(MakeGroundShadow(0.38, 0.24));
            // Pelvis + green battle tunic skirt / front & back tabards
            root.Children.Add(Part(MakeEllipsoid(0.205, 0.130, 0.155, 12, 18, 0, 0.88, 0), emeraldOuter));
            var frontTabard = MakeCurvedSheet(5, 4, (u, v) => new Point3D((u - 0.5) * (0.20 + 0.04 * v), 0.90 - 0.50 * v, 0.16 + 0.02 * v));
            root.Children.Add(Part(frontTabard, emeraldOuter, null, emeraldInner));

            // Heavy articulated iron-armored Doom legs resting flat at y = 0!
            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            lThigh = MakePivot(out lThighP, 0.132, 0.88, 0, new Vector3D(1, 0, 0), -18);
            rThigh = MakePivot(out rThighP, -0.132, 0.88, 0, new Vector3D(1, 0, 0), 18);
            lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 22);
            rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 16);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.104, 0.104, 0.104, 8, 12), ironDark));
                tp.Children.Add(Part(MakeLimb(0.116, 0.108, 0.088, 0.42, 1.05, 0.36, 18), ironPlate));
                tp.Children.Add(Part(MakeEllipsoid(0.088, 0.084, 0.096, 10, 14, 0, -0.41, 0.032), ironDark));
            }
            AddSculptedBoot(lKneeP, 0.46, ironPlate, ironPlate, ironDark, 1.06, ironDark, 0.18);
            AddSculptedBoot(rKneeP, 0.46, ironPlate, ironPlate, ironDark, 1.06, ironDark, 0.18);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            root.Children.Add(lThighP); root.Children.Add(rThighP);

            // Broad armored torso + waist twist + twin iconic GOLD cloak clasps + leather belt!
            Model3DGroup torsoG;
            MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 8);
            torsoYaw = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYaw));
            torsoG.Children.Add(Part(MakeHeroTorso(1.10, 1.00), doomTorsoMat));
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.10, 0.214, 0.162), new RingSpec(0.02, 0.220, 0.166) }, 20, true, true), leather));
            torsoG.Children.Add(Part(MakeBox(0.095, 0.078, 0.044, 0, 0.06, 0.172), goldClasp));
            // Twin golden chest medallions + chain strap holding emerald cloak!
            torsoG.Children.Add(Part(MakeEllipsoid(0.062, 0.062, 0.026, 10, 16, 0.185, 0.47, 0.205), goldClasp));
            torsoG.Children.Add(Part(MakeEllipsoid(0.062, 0.062, 0.026, 10, 16, -0.185, 0.47, 0.205), goldClasp));
            torsoG.Children.Add(Part(MakeBox(0.32, 0.022, 0.022, 0, 0.46, 0.212), goldClasp));
            foreach (var sx in new[] { 1.0, -1.0 })
                torsoG.Children.Add(Part(MakeEllipsoid(0.146, 0.110, 0.132, 10, 16, sx * 0.33, 0.50, 0.0), emeraldOuter));

            // Flowing royal emerald-green Doctor Doom cape!
            var doomCape = MakeCurvedSheet(10, 12, (u, v) =>
            {
                double s = u - 0.5;
                double w = 0.28 + 0.36 * Math.Pow(v, 0.72);
                return new Point3D(s * 2.0 * w, -1.26 * v + 0.06 * Math.Cos(s * Math.PI * 2.0) * v,
                    -0.14 * v - 0.36 * Math.Pow(v, 1.32) + 0.07 * Math.Cos(u * 3.0 * Math.PI) * v);
            });
            torsoG.Children.Add(Part(doomCape, emeraldOuter, Place(0, 0.57, -0.12, 34, 0, 0), emeraldInner));

            // Iron Doom Mask: sleek painted riveted faceplate + flush glowing white-green eye slits + continuous emerald draped hood!
            Model3DGroup headG;
            headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0), -6);
            headG.Children.Add(Part(MakeLimb(0.092, 0.098, 0.114, 0.12, 1.0, 0.5, 14), ironDark));
            headG.Children.Add(Part(MakeSculptedHead(0.96, 0.96, 0.98), doomMaskMat));
            // Subtle flush sculpted nose ridge (no boxy floating bars!)
            headG.Children.Add(Part(MakeBox(0.022, 0.056, 0.020), ironPlate, Place(0, 0.194, 0.174)));
            // Razor-sharp glowing white-green eyes nested right inside recessed eye cavities
            headG.Children.Add(Part(MakeBox(0.040, 0.013, 0.014), magicGreen, Place(0.046, 0.218, 0.174, 0, 14, 10)));
            headG.Children.Add(Part(MakeBox(0.040, 0.013, 0.014), magicGreen, Place(-0.046, 0.218, 0.174, 0, -14, -10)));
            headG.Children.Add(Part(MakeBox(0.024, 0.008, 0.016), magicCore, Place(0.046, 0.218, 0.177, 0, 14, 10)));
            headG.Children.Add(Part(MakeBox(0.024, 0.008, 0.016), magicCore, Place(-0.046, 0.218, 0.177, 0, -14, -10)));
            var doomHood = MakeCurvedSheet(14, 20, (u, v) =>
            {
                double ang = (u - 0.5) * 1.28 * Math.PI;
                double y = 0.430 - 0.46 * v - 0.03 * (1 - Math.Cos(ang)) * (1 - v);
                double dome = Math.Sin(Math.Min(1.0, v * 1.08 + 0.05) * Math.PI * 0.52);
                double rX = 0.04 + 0.178 * dome;
                double rZ = 0.06 + 0.178 * dome;
                double browFwd = 0.088 * Math.Pow(Math.Abs(u - 0.5) * 2.0, 1.5) * Math.Sin(v * Math.PI * 0.92);
                double peakFwd = 0.11 * Math.Pow(1.0 - v, 1.2) * Math.Cos(ang * 0.6);
                double x = rX * Math.Sin(ang);
                double z = -rZ * Math.Cos(ang) + browFwd + peakFwd;
                if (v > 0.72) { double fl = (v - 0.72) / 0.28; x *= 1.0 + 0.34 * fl; z *= 1.0 + 0.22 * fl; }
                return new Point3D(x, y, z);
            });
            headG.Children.Add(Part(doomHood, emeraldInner, null, emeraldOuter));
            torsoG.Children.Add(headG);

            // Articulated armored gauntlets + glowing EMERALD ELDITCH SORCERY BLAST shooting at Thor!
            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            rArm = MakePivot(out rArmP, -0.33, 0.48, 0, new Vector3D(1, 0, 0), -58);
            lArm = MakePivot(out lArmP, 0.33, 0.48, 0, new Vector3D(1, 0, 0), -46);
            rElb = MakePivot(out rElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -28);
            lElb = MakePivot(out lElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -36);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.094, 0.088, 0.072, 0.29, 1.04, 0.36, 16), ironPlate));
                ap.Children.Add(Part(MakeEllipsoid(0.068, 0.068, 0.068, 8, 12, 0, -0.29, 0), ironDark));
            }
            foreach (var ep in new[] { lElbP, rElbP })
            {
                ep.Children.Add(Part(MakeLimb(0.080, 0.076, 0.062, 0.26, 1.04, 0.32, 16), ironPlate));
                AddFist(ep, -0.29, ironPlate, 1.02, ironDark);
            }
            // Right palm: glowing green eldritch plasma sphere + forward energy bolt aimed straight at Thor!
            rElbP.Children.Add(Part(MakeEllipsoid(0.085, 0.085, 0.085, 10, 14, 0, -0.32, 0.08), magicGreen));
            rElbP.Children.Add(Part(MakeEllipsoid(0.048, 0.048, 0.048, 8, 10, 0, -0.32, 0.08), magicCore));
            doomBlastScale = new ScaleTransform3D(0.01, 0.01, 0.01);
            var dbWrap = new Model3DGroup { Transform = new Transform3DGroup { Children = { doomBlastScale, Place(0, -0.32, 0.16) } } };
            dbWrap.Children.Add(MakeLightningBolt(0.84, 0.046, magicGreen));
            dbWrap.Children.Add(MakeLightningBolt(0.82, 0.022, magicCore));
            rElbP.Children.Add(dbWrap);

            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            root.Children.Add(torsoG);
            return root;
        }

        // Articulated armored Doombot / Latverian Heavy Enforcer supporting Doctor Doom
        static Model3DGroup MakeRealisticEnemy(bool isWarlord, double scale,
            out TranslateTransform3D slide, out TranslateTransform3D hop, out AxisAngleRotation3D lean, out AxisAngleRotation3D torsoYaw,
            out AxisAngleRotation3D lThigh, out AxisAngleRotation3D lKnee, out AxisAngleRotation3D rThigh, out AxisAngleRotation3D rKnee,
            out AxisAngleRotation3D rArm, out AxisAngleRotation3D rElb, out AxisAngleRotation3D lArm, out AxisAngleRotation3D lElb,
            out AxisAngleRotation3D headPitch)
        {
            var undersuit = MakeSolidMat(isWarlord ? "#1A2226" : "#1C1A19", "#556068", 32);
            var steelPlate = MakeSolidMat(isWarlord ? "#5A6572" : "#444954", "#E2ECFA", 104);
            var trimMat = MakeSolidMat(isWarlord ? "#1B7A46" : "#8F6D48", isWarlord ? "#7AF0A8" : "#FFDDA8", 92);
            var leather = MakeSolidMat("#30231C", "#785D4C", 28);
            var bladeSteel = MakeSolidMat("#C8D2E0", "#FFFFFF", 135);
            var visorGlow = MakeGlowMat(isWarlord ? "#4DFF88" : "#FF3D45");
            var clothMat = MakeSolidMat(isWarlord ? "#0E5C34" : "#3A2C24", "#4DC47E", 22);

            // Baked riveted dark-plate torso armor texture (scaled to 128x128 in RenderTex!)
            var armorTex = RenderTex(512, 512, dc =>
            {
                string baseHex = isWarlord ? "#323E52" : "#3B3E47";
                string trimHex = isWarlord ? "#7892B8" : "#967248";
                dc.DrawRectangle(new SolidColorBrush(Hex(baseHex)), null, new Rect(0, 0, 512, 512));
                var seam = new Pen(new SolidColorBrush(Hex("#14171D")), 6);
                var trim = new Pen(new SolidColorBrush(Hex(trimHex)), 7);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(70, 220, 232, 255)), 3.5);
                // Layered cuirass plates & abdominal lames
                dc.DrawGeometry(null, seam, Geometry.Parse("M140,120 L256,196 L372,120 M162,255 L350,255 M172,320 L340,320 M180,382 L332,382 M256,196 L256,420"));
                dc.DrawGeometry(null, trim, Geometry.Parse("M164,132 L256,188 L348,132"));
                dc.DrawGeometry(null, hi, Geometry.Parse("M166,248 L346,248"));
                // Ribbed shoulder straps & brass/steel chest rivets
                dc.DrawRectangle(new SolidColorBrush(Hex("#25201D")), seam, new Rect(150, 412, 212, 46));
                var rivet = new SolidColorBrush(Hex(trimHex));
                foreach (var rx in new[] { 186, 326 })
                    foreach (var ry in new[] { 170, 232, 292, 352 })
                        dc.DrawEllipse(rivet, null, new Point(rx, ry), 7, 7);
                // Subtle glowing battle-core slit
                dc.DrawEllipse(new SolidColorBrush(Hex(isWarlord ? "#FF6E2A" : "#C84238")), null, new Point(256, 208), 16, 10);
                PaintMuscleShading(dc, 512, 512, 68);
            });
            var armorMat = MakeMat(armorTex, "#C0D0E4", 82);

            // Battle-scarred masked helm texture
            var helmTex = RenderTex(256, 256, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex(isWarlord ? "#2B3547" : "#343740")), null, new Rect(0, 0, 256, 256));
                var dark = new SolidColorBrush(Hex("#0F1217"));
                // Deep T-visor opening + faceplate breathing vents
                dc.DrawGeometry(dark, null, Geometry.Parse("M68,96 L188,96 L176,126 L138,124 L138,192 L118,192 L118,124 L80,126 Z"));
                var vent = new Pen(new SolidColorBrush(Hex(isWarlord ? "#7892B8" : "#967248")), 4);
                dc.DrawLine(vent, new Point(88, 152), new Point(112, 162));
                dc.DrawLine(vent, new Point(168, 152), new Point(144, 162));
                dc.DrawLine(vent, new Point(88, 170), new Point(112, 180));
                dc.DrawLine(vent, new Point(168, 170), new Point(144, 180));
            });
            var helmMat = MakeMat(helmTex, "#B8C8DE", 92);

            var root = new Model3DGroup();
            slide = new TranslateTransform3D(0, 0, 0);
            hop = new TranslateTransform3D(0, 0, 0);
            lean = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 8);
            var xf = new Transform3DGroup();
            xf.Children.Add(new ScaleTransform3D(scale, scale, scale));
            xf.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180))); // face Thor (-Z)
            xf.Children.Add(new RotateTransform3D(lean));
            xf.Children.Add(hop);
            xf.Children.Add(slide);
            root.Transform = xf;

            root.Children.Add(MakeGroundShadow(0.36, 0.22));
            // Pelvis + armored tassets
            root.Children.Add(Part(MakeEllipsoid(0.198, 0.125, 0.148, 12, 18, 0, 0.88, 0), undersuit));
            root.Children.Add(Part(MakeBox(0.14, 0.24, 0.04), steelPlate, Place(0.18, 0.74, 0.04, 0, 0, -10)));
            root.Children.Add(Part(MakeBox(0.14, 0.24, 0.04), steelPlate, Place(-0.18, 0.74, 0.04, 0, 0, 10)));

            // Articulated armored legs with sculpted boots resting cleanly at y = 0!
            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            lThigh = MakePivot(out lThighP, 0.128, 0.88, 0, new Vector3D(1, 0, 0), -18);
            rThigh = MakePivot(out rThighP, -0.128, 0.88, 0, new Vector3D(1, 0, 0), 18);
            lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 22);
            rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 16);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.100, 0.100, 0.100, 8, 12), undersuit));
                tp.Children.Add(Part(MakeLimb(0.112, 0.104, 0.084, 0.42, 1.05, 0.36, 16), steelPlate));
                tp.Children.Add(Part(MakeEllipsoid(0.084, 0.080, 0.092, 10, 14, 0, -0.41, 0.030), trimMat));
            }
            AddSculptedBoot(lKneeP, 0.46, undersuit, steelPlate, leather, 1.04, trimMat, 0.24);
            AddSculptedBoot(rKneeP, 0.46, undersuit, steelPlate, leather, 1.04, trimMat, 0.24);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            root.Children.Add(lThighP); root.Children.Add(rThighP);

            // Broad armored torso + waist twist
            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 8);
            torsoYaw = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYaw));
            torsoG.Children.Add(Part(MakeHeroTorso(isWarlord ? 1.08 : 1.00, 0.96), armorMat));
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.10, 0.206, 0.156), new RingSpec(0.02, 0.214, 0.162) }, 18, true, true), leather));
            torsoG.Children.Add(Part(MakeBox(0.085, 0.075, 0.042, 0, 0.06, 0.165), trimMat));
            // Layered armored pauldrons with ridge trim
            foreach (var sx in new[] { 1.0, -1.0 })
            {
                torsoG.Children.Add(Part(MakeEllipsoid(0.142, 0.108, 0.130, 10, 14, sx * 0.32, 0.50, 0.0), steelPlate));
                torsoG.Children.Add(Part(MakeEllipsoid(0.150, 0.036, 0.138, 8, 12, sx * 0.33, 0.555, 0.0), trimMat));
                if (isWarlord)
                    torsoG.Children.Add(Part(MakeCone(0.040, 0.040, 0.16, sx * 0.06, -0.04, 8), trimMat, Place(sx * 0.38, 0.56, 0.0)));
            }
            // Tattered dark shoulder sash / warlord fur cloak
            var cloakMesh = MakeCurvedSheet(6, 8, (u, v) =>
            {
                double s = u - 0.5;
                double w = (isWarlord ? 0.28 : 0.18) + 0.22 * v;
                return new Point3D(s * 2 * w, -0.92 * v, -0.14 - 0.28 * v + 0.04 * Math.Cos(u * 4 * Math.PI) * v);
            });
            torsoG.Children.Add(Part(cloakMesh, clothMat, Place(0, 0.56, -0.02, 22, 0, 0), undersuit));

            // Realistic armored war-helm + glowing visor eye slits!
            Model3DGroup headG;
            headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0), -6);
            headG.Children.Add(Part(MakeLimb(0.088, 0.092, 0.108, 0.12, 1.0, 0.5, 12), undersuit));
            headG.Children.Add(Part(MakeSculptedHead(0.95, 0.96, 0.98), helmMat));
            headG.Children.Add(Part(MakeBox(0.046, 0.016, 0.022, 0.046, 0.214, 0.172), visorGlow, Place(0, 0, 0, 0, 14, 10)));
            headG.Children.Add(Part(MakeBox(0.046, 0.016, 0.022, -0.046, 0.214, 0.172), visorGlow, Place(0, 0, 0, 0, -14, -10)));
            if (isWarlord)
            {
                // Curved iron Viking-warlord horns + forehead crest
                headG.Children.Add(Part(MakeBox(0.036, 0.14, 0.22, 0, 0.36, -0.01), trimMat));
                headG.Children.Add(Part(MakeCone(0.032, 0.032, 0.20, 0.08, 0.04, 8), trimMat, Place(0.14, 0.29, 0.02, 12, 0, -34)));
                headG.Children.Add(Part(MakeCone(0.032, 0.032, 0.20, -0.08, 0.04, 8), trimMat, Place(-0.14, 0.29, 0.02, 12, 0, 34)));
            }
            else
            {
                // Sleek armored ridge brow
                headG.Children.Add(Part(MakeBox(0.032, 0.09, 0.21, 0, 0.36, 0.01), trimMat));
            }
            torsoG.Children.Add(headG);

            // Articulated Arms & Realistic Forged Weapons
            Model3DGroup lArmP, rArmP, lElbP, rElbP;
            rArm = MakePivot(out rArmP, -0.32, 0.48, 0, new Vector3D(1, 0, 0), -46);
            lArm = MakePivot(out lArmP, 0.32, 0.48, 0, new Vector3D(1, 0, 0), -38);
            rElb = MakePivot(out rElbP, 0, -0.28, 0, new Vector3D(1, 0, 0), -34);
            lElb = MakePivot(out lElbP, 0, -0.28, 0, new Vector3D(1, 0, 0), -48);
            foreach (var ap in new[] { lArmP, rArmP })
            {
                ap.Children.Add(Part(MakeLimb(0.088, 0.082, 0.068, 0.28, 1.04, 0.36, 14), undersuit));
                ap.Children.Add(Part(MakeEllipsoid(0.062, 0.062, 0.062, 8, 10, 0, -0.28, 0), steelPlate));
            }
            foreach (var ep in new[] { lElbP, rElbP })
            {
                ep.Children.Add(Part(MakeLimb(0.074, 0.070, 0.058, 0.25, 1.04, 0.32, 14), steelPlate));
                AddFist(ep, -0.28, leather, 0.98, trimMat);
            }
            if (isWarlord)
            {
                // Heavy steel halberd / war spear held firmly in right hand!
                rElbP.Children.Add(Part(MakeBox(0.032, 0.032, 1.18, 0, -0.28, 0.26), leather));
                rElbP.Children.Add(Part(MakeBox(0.026, 0.060, 0.34, 0, -0.28, 0.92), bladeSteel));
                rElbP.Children.Add(Part(MakeBox(0.032, 0.200, 0.14, 0, -0.36, 0.78), steelPlate));
                rElbP.Children.Add(Part(MakeBox(0.036, 0.026, 0.30, 0, -0.28, 0.92), visorGlow));
            }
            else
            {
                // Forged curved marauder war-sword in right hand + round strapped iron buckler shield on left forearm!
                rElbP.Children.Add(Part(MakeBox(0.032, 0.040, 0.18, 0, -0.28, 0.04), leather));
                rElbP.Children.Add(Part(MakeBox(0.088, 0.120, 0.032, 0, -0.28, 0.13), trimMat));
                rElbP.Children.Add(Part(MakeBox(0.024, 0.062, 0.52, 0, -0.28, 0.40), bladeSteel));
                rElbP.Children.Add(Part(MakeCone(0.036, 0.016, 0.14, 0, 0, 6), bladeSteel, Place(0, -0.28, 0.65, 90, 0, 0)));
                // Round hammered shield strapped firmly on left forearm
                lElbP.Children.Add(Part(MakeEllipsoid(0.24, 0.24, 0.036, 12, 18, 0.06, -0.20, 0.08), steelPlate, Place(0, 0, 0, 0, 35, 0)));
                lElbP.Children.Add(Part(MakeEllipsoid(0.09, 0.09, 0.050, 8, 12, 0.06, -0.20, 0.10), trimMat, Place(0, 0, 0, 0, 35, 0)));
            }
            lArmP.Children.Add(lElbP); rArmP.Children.Add(rElbP);
            torsoG.Children.Add(lArmP); torsoG.Children.Add(rArmP);
            root.Children.Add(torsoG);
            return root;
        }

        // =========================================================================
        // 5. THOR vs. DOCTOR DOOM (& Armored Doombot!) — 5-Beat Cinema Fight!
        // =========================================================================
        public static Hero3D BuildThor()
        {
            var darkArmor = MakeSolidMat("#1E2430", "#95A8C2", 78);
            var chainMail = MakeSolidMat("#5A6578", "#DCE6F4", 98);
            var silverPlate = MakeSolidMat("#B4BED0", "#FFFFFF", 125);
            var capeOuter = MakeSolidMat("#C41B24", "#FF7878", 38);
            var capeInner = MakeSolidMat("#7A1016", "#D24848", 24);
            var leatherMat = MakeSolidMat("#3E2B20", "#8A6C56", 34);
            var grootWood = MakeSolidMat("#5C3D28", "#9B7456", 28);
            var uruSteel = MakeSolidMat("#7F8A9A", "#EBF4FF", 132);
            var hairGold = MakeSolidMat("#A87A32", "#E8C472", 34);
            var skinMat = MakeSolidMat("#E6B896", "#FFE0C6", 20);
            var stormCyan = MakeGlowMat("#5CEBFF");
            var stormWhite = MakeGlowMat("#FFFFFF");

            // Forged Uru-metal Mjolnir texture with chamfered steel edges, Nordic rune borders & glowing Triquetra!
            var mjolnirTex = RenderTex(256, 256, dc =>
            {
                var bg = new LinearGradientBrush(Hex("#6C7685"), Hex("#9BA6B6"), 45);
                dc.DrawRectangle(bg, null, new Rect(0, 0, 256, 256));
                var edge = new Pen(new SolidColorBrush(Hex("#39424E")), 12);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(140, 240, 248, 255)), 5);
                var rune = new Pen(new SolidColorBrush(Color.FromArgb(200, 120, 240, 255)), 3.5);
                dc.DrawRectangle(null, edge, new Rect(14, 14, 228, 228));
                dc.DrawRectangle(null, hi, new Rect(26, 26, 204, 204));
                dc.DrawRectangle(null, rune, new Rect(38, 38, 180, 180));
                // Nordic knotwork / Triquetra center emblem glowing subtly with Odinforce!
                dc.DrawEllipse(null, rune, new Point(128, 128), 46, 46);
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(215, 190, 248, 255)), 4),
                    Geometry.Parse("M128,84 L168,154 L88,154 Z M128,172 L88,102 L168,102 Z"));
                // Forged hammered steel pits/wear lines
                var scratch = new Pen(new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), 2);
                dc.DrawLine(scratch, new Point(48, 74), new Point(92, 62));
                dc.DrawLine(scratch, new Point(160, 186), new Point(210, 174));
            });
            var mjolnirMat = MakeMat(mjolnirTex, "#FFFFFF", 148);

            // Leather-wrapped grip texture (diagonal dark brown cords + silver highlights)
            var gripTex = RenderTex(256, 256, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#4A301F")), null, new Rect(0, 0, 256, 256));
                var seam = new Pen(new SolidColorBrush(Hex("#24150C")), 10);
                var hi = new Pen(new SolidColorBrush(Color.FromArgb(90, 190, 138, 96)), 5);
                for (int y = -128; y <= 384; y += 34)
                {
                    dc.DrawLine(seam, new Point(0, y), new Point(256, y + 36));
                    dc.DrawLine(hi, new Point(0, y + 6), new Point(256, y + 42));
                }
            });
            var gripMat = MakeMat(gripTex, "#8E6A4C", 34);

            // Organic gnarled Groot-wood texture for Stormbreaker's curved handle!
            var barkTex = RenderTex(256, 256, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#4E3524")), null, new Rect(0, 0, 256, 256));
                var dark = new Pen(new SolidColorBrush(Hex("#2B1B11")), 7);
                var ridge = new Pen(new SolidColorBrush(Hex("#7C5A40")), 5);
                for (int x = 16; x <= 240; x += 28)
                {
                    dc.DrawGeometry(null, dark, Geometry.Parse(string.Format("M{0},0 Q{1},64 {0},128 Q{2},192 {0},256", x, x + 12, x - 12)));
                    dc.DrawGeometry(null, ridge, Geometry.Parse(string.Format("M{0},0 Q{1},64 {0},128 Q{2},192 {0},256", x + 6, x + 18, x - 6)));
                }
            });
            var barkMat = MakeMat(barkTex, "#9E7858", 24);

            // Brushed forged Uru-steel blade texture with razor-bright electric-blue cutting bevel!
            var axeBladeTex = RenderTex(256, 256, dc =>
            {
                var bg = new LinearGradientBrush(Hex("#4B5564"), Hex("#C8D4E4"), 0);
                dc.DrawRectangle(bg, null, new Rect(0, 0, 256, 256));
                var glow = new LinearGradientBrush(Color.FromArgb(0, 92, 235, 255), Color.FromArgb(245, 195, 250, 255), 0);
                dc.DrawRectangle(glow, null, new Rect(192, 0, 64, 256));
                var seam = new Pen(new SolidColorBrush(Hex("#28303B")), 4);
                dc.DrawLine(seam, new Point(156, 0), new Point(156, 256));
                // Glowing Nordic etched power lines across axe flat
                var rune = new Pen(new SolidColorBrush(Color.FromArgb(170, 92, 235, 255)), 4);
                dc.DrawLine(rune, new Point(40, 128), new Point(178, 128));
                dc.DrawLine(rune, new Point(88, 86), new Point(148, 128));
                dc.DrawLine(rune, new Point(88, 170), new Point(148, 128));
            });
            var axeBladeMat = MakeMat(axeBladeTex, "#FFFFFF", 155);

            // Asgardian chestplate texture with 6 brushed-silver circular discs & glowing lightning cracks
            var torsoTex = RenderTex(1024, 1024, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#1F2532")), null, new Rect(0, 0, 1024, 1024));
                var seam = new Pen(new SolidColorBrush(Hex("#4A5568")), 9);
                var boltPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 92, 235, 255)), 11);
                var disc = new SolidColorBrush(Hex("#B4BED0"));
                var discEdge = new Pen(new SolidColorBrush(Hex("#394252")), 12);
                var inner = new SolidColorBrush(Hex("#7B889B"));
                dc.DrawGeometry(null, seam, Geometry.Parse("M310,190 L512,350 L714,190 M360,460 L664,460 M385,600 L639,600 M400,745 L624,745 M512,350 L512,830"));
                dc.DrawLine(boltPen, new Point(392, 278), new Point(632, 278));
                dc.DrawLine(boltPen, new Point(404, 480), new Point(620, 480));
                dc.DrawLine(boltPen, new Point(392, 278), new Point(404, 480));
                dc.DrawLine(boltPen, new Point(632, 278), new Point(620, 480));
                double[,] pts = { {392, 278, 52}, {632, 278, 52}, {404, 480, 44}, {620, 480, 44}, {418, 665, 36}, {606, 665, 36} };
                for (int i = 0; i < 6; i++)
                {
                    dc.DrawEllipse(disc, discEdge, new Point(pts[i, 0], pts[i, 1]), pts[i, 2], pts[i, 2]);
                    dc.DrawEllipse(inner, null, new Point(pts[i, 0], pts[i, 1]), pts[i, 2] * 0.45, pts[i, 2] * 0.45);
                }
                dc.DrawRectangle(new SolidColorBrush(Hex("#8E1920")), null, new Rect(330, 810, 364, 58));
                PaintMuscleShading(dc, 1024, 1024, 58);
            });
            var torsoMat = MakeMat(torsoTex, "#C8D6EA", 88);

            // Crisp sculpted MCU Thor face: warm skin cheeks/forehead/nose clearly distinct from trimmed darker-blonde beard & brows!
            var headTex = RenderTex(512, 512, dc =>
            {
                dc.DrawRectangle(new SolidColorBrush(Hex("#A87A32")), null, new Rect(0, 0, 512, 512));
                // Clean sculpted skin face & forehead
                dc.DrawGeometry(new SolidColorBrush(Hex("#E8B996")), null, Geometry.Parse("M164,132 Q256,104 348,132 L344,322 Q256,410 168,322 Z"));
                // Swept hairline across top forehead
                dc.DrawGeometry(new SolidColorBrush(Hex("#9E702B")), null, Geometry.Parse("M150,80 L362,80 L356,158 Q304,134 256,148 Q208,134 156,158 Z"));
                // Subtle cheekbone & nose bridge shading
                var cheek = new LinearGradientBrush(Color.FromArgb(65, 130, 74, 48), Color.FromArgb(0, 130, 74, 48), 0);
                dc.DrawRectangle(cheek, null, new Rect(164, 190, 54, 110));
                var cheekR = new LinearGradientBrush(Color.FromArgb(0, 130, 74, 48), Color.FromArgb(65, 130, 74, 48), 0);
                dc.DrawRectangle(cheekR, null, new Rect(294, 190, 54, 110));
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(90, 150, 90, 60)), 8), new Point(256, 206), new Point(256, 286));
                // Fierce thick angled warrior eyebrows
                var brow = new Pen(new SolidColorBrush(Hex("#784F1E")), 11) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(brow, new Point(190, 196), new Point(242, 214));
                dc.DrawLine(brow, new Point(322, 196), new Point(270, 214));
                // Dark eye recess contrast behind glowing lightning eyes
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, 26, 48, 68)), null, new Point(216, 228), 22, 14);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, 26, 48, 68)), null, new Point(296, 228), 22, 14);
                // Distinct trimmed darker-blonde Viking beard hugging jaw (leaves cheeks & stern mouth visible!)
                var bBrush = new SolidColorBrush(Hex("#845B22"));
                var bPen = new Pen(new SolidColorBrush(Hex("#5C3D14")), 4);
                dc.DrawGeometry(bBrush, bPen, Geometry.Parse("M164,284 L196,294 L208,334 Q256,368 304,334 L316,294 L348,284 L336,386 Q256,466 176,386 Z"));
                // Mustache cleanly framing lips
                dc.DrawGeometry(new SolidColorBrush(Hex("#9A6E2C")), bPen, Geometry.Parse("M206,304 Q256,282 306,304 Q292,324 256,314 Q220,324 206,304 Z"));
                dc.DrawLine(new Pen(new SolidColorBrush(Hex("#5E3426")), 6), new Point(234, 326), new Point(278, 326));
                // Sideburns linking beard into hair
                dc.DrawRectangle(bBrush, null, new Rect(156, 178, 22, 118));
                dc.DrawRectangle(bBrush, null, new Rect(334, 178, 22, 118));
            });
            var headMat = MakeMat(headTex, "#F2D8BC", 28);

            var root = new Model3DGroup();

            // ---- Ground shockwave ring on slam / superhero landing! ----
            var ringScale = new ScaleTransform3D(0.01, 1.0, 0.01);
            var ringMesh = MakeLathe(new[] { new RingSpec(0.025, 0.56, 0.38), new RingSpec(0.010, 0.62, 0.42) }, 24, false, false);
            var ringModel = Part(ringMesh, stormCyan);
            ringModel.Transform = new Transform3DGroup { Children = { ringScale, new TranslateTransform3D(0, 0.01, -0.52) } };
            root.Children.Add(ringModel);

            // ---- THOR ----
            var thorShift = new TranslateTransform3D(0, 0, -0.72);
            var thorHop = new TranslateTransform3D(0, 0, 0);
            var thor = new Model3DGroup { Transform = new Transform3DGroup { Children = { thorHop, thorShift } } };
            root.Children.Add(thor);
            thor.Children.Add(MakeGroundShadow(0.40, 0.25));

            thor.Children.Add(Part(MakeEllipsoid(0.212, 0.135, 0.160, 12, 20, 0, 0.88, 0), darkArmor));
            thor.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.92, 0.222, 0.168), new RingSpec(0.70, 0.258, 0.194) }, 22, true, true), darkArmor));

            Model3DGroup lThighP, rThighP, lKneeP, rKneeP;
            var lThigh = MakePivot(out lThighP, 0.136, 0.88, 0, new Vector3D(1, 0, 0), -20);
            var rThigh = MakePivot(out rThighP, -0.136, 0.88, 0, new Vector3D(1, 0, 0), 22);
            var lKnee = MakePivot(out lKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 24);
            var rKnee = MakePivot(out rKneeP, 0, -0.42, 0, new Vector3D(1, 0, 0), 18);
            foreach (var tp in new[] { lThighP, rThighP })
            {
                tp.Children.Add(Part(MakeEllipsoid(0.108, 0.108, 0.108, 10, 14), darkArmor));
                tp.Children.Add(Part(MakeLimb(0.122, 0.112, 0.090, 0.42, 1.05, 0.36, 20), darkArmor));
                tp.Children.Add(Part(MakeEllipsoid(0.088, 0.082, 0.096, 10, 16, 0, -0.41, 0.030), silverPlate));
            }
            AddSculptedBoot(lKneeP, 0.46, darkArmor, leatherMat, darkArmor, 1.06, silverPlate, 0.18);
            AddSculptedBoot(rKneeP, 0.46, darkArmor, leatherMat, darkArmor, 1.06, silverPlate, 0.18);
            lThighP.Children.Add(lKneeP); rThighP.Children.Add(rKneeP);
            thor.Children.Add(lThighP); thor.Children.Add(rThighP);

            Model3DGroup torsoG;
            var torsoPitch = MakePivot(out torsoG, 0, 0.92, 0, new Vector3D(1, 0, 0), 10);
            var torsoYaw = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            ((Transform3DGroup)torsoG.Transform).Children.Insert(0, new RotateTransform3D(torsoYaw));
            torsoG.Children.Add(Part(MakeHeroTorso(1.14, 1.02), torsoMat));
            torsoG.Children.Add(Part(MakeLathe(new[] { new RingSpec(0.10, 0.214, 0.162), new RingSpec(0.02, 0.220, 0.166) }, 22, true, true), leatherMat));
            torsoG.Children.Add(Part(MakeBox(0.095, 0.080, 0.044, 0, 0.06, 0.170), silverPlate));
            foreach (var sx in new[] { 1.0, -1.0 })
            {
                torsoG.Children.Add(Part(MakeEllipsoid(0.150, 0.114, 0.136, 12, 16, sx * 0.34, 0.50, 0.0), chainMail));
                torsoG.Children.Add(Part(MakeEllipsoid(0.072, 0.072, 0.026, 10, 16, sx * 0.19, 0.48, 0.205), silverPlate));
            }

            Model3DGroup capeP;
            var capeSwing = MakePivot(out capeP, 0, 0.58, -0.14, new Vector3D(1, 0, 0), 40);
            var capeMesh = MakeCurvedSheet(10, 12, (u, v) =>
            {
                double s = u - 0.5;
                double halfW = 0.26 + 0.38 * Math.Pow(v, 0.72);
                double x = s * 2.0 * halfW;
                double y = -1.24 * v + 0.08 * Math.Cos(s * Math.PI * 2.0) * v;
                double z = -0.12 * v - 0.38 * Math.Pow(v, 1.30) + 0.07 * Math.Cos(u * 3.0 * Math.PI) * v;
                return new Point3D(x, y, z);
            });
            capeP.Children.Add(Part(capeMesh, capeOuter, null, capeInner));
            torsoG.Children.Add(capeP);

            // Sculpted Thor head: clean sculpted skin face, subtle flush brows/eyes, swept golden Viking hair (no round chin ball!)
            Model3DGroup headG;
            var headPitch = MakePivot(out headG, 0, 0.62, 0.01, new Vector3D(1, 0, 0), -6);
            headG.Children.Add(Part(MakeLimb(0.095, 0.100, 0.114, 0.12, 1.0, 0.5, 14), skinMat));
            headG.Children.Add(Part(MakeSculptedHead(0.98, 0.98, 1.00), headMat));
            headG.Children.Add(Part(MakeBox(0.022, 0.050, 0.020), skinMat, Place(0, 0.192, 0.172)));
            // Swept-back golden Viking hair (pulled cleanly off the forehead & sides)
            headG.Children.Add(Part(MakeEllipsoid(0.166, 0.098, 0.168, 12, 16, 0, 0.348, -0.042), hairGold));
            headG.Children.Add(Part(MakeEllipsoid(0.068, 0.115, 0.120, 10, 14, 0.128, 0.235, -0.078), hairGold));
            headG.Children.Add(Part(MakeEllipsoid(0.068, 0.115, 0.120, 10, 14, -0.128, 0.235, -0.078), hairGold));
            headG.Children.Add(Part(MakeCone(0.092, 0.066, 0.30, 0, -0.10, 10), hairGold, Place(0, 0.25, -0.145, 152, 0, 0)));
            // Piercing electric-blue lightning eyes nestled flush inside painted eye recesses!
            headG.Children.Add(Part(MakeBox(0.038, 0.013, 0.014), stormCyan, Place(0.046, 0.222, 0.168, 0, 14, 6)));
            headG.Children.Add(Part(MakeBox(0.038, 0.013, 0.014), stormCyan, Place(-0.046, 0.222, 0.168, 0, -14, -6)));
            headG.Children.Add(Part(MakeBox(0.022, 0.008, 0.016), stormWhite, Place(0.046, 0.222, 0.171, 0, 14, 6)));
            headG.Children.Add(Part(MakeBox(0.022, 0.008, 0.016), stormWhite, Place(-0.046, 0.222, 0.171, 0, -14, -6)));
            torsoG.Children.Add(headG);

            // ---- LEFT ARM: REALISTIC FORGED MJOLNIR (Beveled rune head, leather grip, pommel & wrist strap!) ----
            Model3DGroup lArmP, lElbP;
            var lArm = MakePivot(out lArmP, 0.35, 0.48, 0, new Vector3D(1, 0, 0), -58);
            var lElb = MakePivot(out lElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -20);
            lArmP.Children.Add(Part(MakeLimb(0.098, 0.092, 0.076, 0.29, 1.04, 0.36, 16), chainMail));
            lArmP.Children.Add(Part(MakeEllipsoid(0.070, 0.070, 0.070, 8, 12, 0, -0.29, 0), silverPlate));
            lElbP.Children.Add(Part(MakeLimb(0.084, 0.080, 0.066, 0.26, 1.04, 0.32, 16), leatherMat));
            AddFist(lElbP, -0.30, skinMat, 1.04, silverPlate);
            // Turned leather-wrapped handle with silver banding rings, pommel & dangling wrist strap!
            lElbP.Children.Add(Part(MakeLimb(0.022, 0.024, 0.020, 0.42, 1.0, 0.5, 12), gripMat, Place(0, -0.30, -0.06, -90, 0, 0)));
            lElbP.Children.Add(Part(MakeEllipsoid(0.032, 0.032, 0.022, 8, 12, 0, -0.30, -0.07), silverPlate));
            lElbP.Children.Add(Part(MakeEllipsoid(0.030, 0.030, 0.018, 8, 12, 0, -0.30, 0.25), silverPlate));
            lElbP.Children.Add(Part(MakeBox(0.014, 0.090, 0.018), leatherMat, Place(0, -0.36, -0.10, 25, 0, 0)));
            // Beveled chamfered Uru steel hammer head (core + slightly inset end-caps for true forged bevel look!)
            lElbP.Children.Add(Part(MakeBox(0.168, 0.255, 0.168), mjolnirMat, Place(0, -0.30, 0.36)));
            lElbP.Children.Add(Part(MakeBox(0.146, 0.285, 0.146), uruSteel, Place(0, -0.30, 0.36)));
            lElbP.Children.Add(Part(MakeBox(0.140, 0.220, 0.194), mjolnirMat, Place(0, -0.30, 0.36)));
            // Subtle cyan rim band wrapping the base neck (leaves the glowing Triquetra rune face completely clean!)
            lElbP.Children.Add(Part(MakeBox(0.172, 0.258, 0.016), stormCyan, Place(0, -0.30, 0.265)));
            // Painterly alpha-blended plasma lightning beam shooting HORIZONTALLY out of Mjolnir into Doctor Doom!
            var plasmaBoltTex = RenderTex(256, 96, dc =>
            {
                DrawPlasmaBolt(dc, 12, 48, 246, 48, 7.0, 22.0, 303);
            });
            var plasmaBoltMat = new EmissiveMaterial(plasmaBoltTex); plasmaBoltMat.Freeze();
            var plasmaPlane = MakeCurvedSheet(2, 2, (u, v) => new Point3D(0, (v - 0.5) * 0.58, u * 1.48));
            var hammerBoltScale = new ScaleTransform3D(0.01, 0.01, 0.01);
            // Rotate +98° around +X so at Mjolnir thrust (lArm ~ -94°), the plasma beam blasts dead-level straight into Doom!
            var hbWrap = new Model3DGroup { Transform = new Transform3DGroup { Children = { hammerBoltScale, Place(0, -0.44, 0.36, 98, 0, 0) } } };
            hbWrap.Children.Add(Part(plasmaPlane, plasmaBoltMat, null, plasmaBoltMat));
            lElbP.Children.Add(hbWrap);
            // Soft radial glowing plasma impact aura for sky slam
            var arcTex = RenderTex(128, 128, dc =>
            {
                var rb = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection {
                        new GradientStop(Color.FromArgb(255, 255, 255, 255), 0.0),
                        new GradientStop(Color.FromArgb(190, 92, 235, 255), 0.35),
                        new GradientStop(Color.FromArgb(0, 30, 140, 255), 1.0)
                    }
                };
                dc.DrawEllipse(rb, null, new Point(64, 64), 60, 60);
            });
            var arcMat = new EmissiveMaterial(arcTex); arcMat.Freeze();
            var arcQuad = MakeCurvedSheet(2, 2, (u, v) => new Point3D(0, (v - 0.5) * 0.62, (u - 0.5) * 0.62));
            var hammerArcScale = new ScaleTransform3D(0.01, 0.01, 0.01);
            var hammerArc = new Model3DGroup { Transform = new Transform3DGroup { Children = { hammerArcScale, Place(0, -0.32, 0.44) } } };
            hammerArc.Children.Add(Part(arcQuad, arcMat, null, arcMat));
            lElbP.Children.Add(hammerArc);
            lArmP.Children.Add(lElbP);
            torsoG.Children.Add(lArmP);

            // ---- RIGHT ARM: REALISTIC FORGED STORMBREAKER (Gnarled Groot handle, root collar, curved steel axe + poll!) ----
            Model3DGroup rArmP, rElbP;
            var rArm = MakePivot(out rArmP, -0.35, 0.48, 0, new Vector3D(1, 0, 0), -110);
            var rElb = MakePivot(out rElbP, 0, -0.29, 0, new Vector3D(1, 0, 0), -20);
            rArmP.Children.Add(Part(MakeLimb(0.098, 0.092, 0.076, 0.29, 1.04, 0.36, 16), chainMail));
            rArmP.Children.Add(Part(MakeEllipsoid(0.070, 0.070, 0.070, 8, 12, 0, -0.29, 0), silverPlate));
            rElbP.Children.Add(Part(MakeLimb(0.084, 0.080, 0.066, 0.26, 1.04, 0.32, 16), leatherMat));
            AddFist(rElbP, -0.30, skinMat, 1.04, silverPlate);
            // Organic tapered gnarled Groot wood handle + knotted wood vines binding the axe socket!
            rElbP.Children.Add(Part(MakeLimb(0.022, 0.032, 0.024, 0.84, 1.06, 0.72, 14), barkMat, Place(0, -0.30, -0.10, -90, 0, 0)));
            rElbP.Children.Add(Part(MakeEllipsoid(0.044, 0.056, 0.050, 8, 12, 0, -0.30, 0.62), barkMat));
            rElbP.Children.Add(Part(MakeEllipsoid(0.036, 0.044, 0.040, 8, 10, 0, -0.30, 0.48), barkMat));
            // Forged Uru axe socket + swept curved bearded blade w/ brushed steel & glowing electric edge!
            rElbP.Children.Add(Part(MakeBox(0.088, 0.145, 0.125), uruSteel, Place(0, -0.30, 0.62)));
            rElbP.Children.Add(Part(MakeBox(0.040, 0.220, 0.155), axeBladeMat, Place(0, -0.45, 0.64)));
            rElbP.Children.Add(Part(MakeCrescent(0.245, 0.118, 0.072, 0.032, 18), axeBladeMat, Place(0, -0.48, 0.68, 0, 90, 180)));
            rElbP.Children.Add(Part(MakeCrescent(0.252, 0.224, 0.024, 0.018, 18), stormCyan, Place(0, -0.48, 0.69, 0, 90, 180)));
            // Chamfered octagonal hammer poll on back of axe head
            rElbP.Children.Add(Part(MakeBox(0.098, 0.120, 0.098), mjolnirMat, Place(0, -0.17, 0.62)));
            rElbP.Children.Add(Part(MakeBox(0.082, 0.155, 0.082), uruSteel, Place(0, -0.16, 0.62)));
            // Soft volumetric radial plasma cleave flash
            var axeFlashScale = new ScaleTransform3D(0.01, 0.01, 0.01);
            var axeFlash = new Model3DGroup { Transform = new Transform3DGroup { Children = { axeFlashScale, Place(0, -0.48, 0.80) } } };
            axeFlash.Children.Add(Part(arcQuad, arcMat, null, arcMat));
            rElbP.Children.Add(axeFlash);
            rArmP.Children.Add(rElbP);
            torsoG.Children.Add(rArmP);
            bodyAddSafe(thor, torsoG);

            // ---- DOCTOR DOOM (front rival!) & ARMORED DOOMBOT (Latverian enforcer behind!) ----
            ScaleTransform3D doomBlastScale;
            TranslateTransform3D e1Slide, e1Hop, e2Slide, e2Hop;
            AxisAngleRotation3D e1Lean, e1Yaw, e1LT, e1LK, e1RT, e1RK, e1RA, e1RE, e1LA, e1LE, e1Head;
            AxisAngleRotation3D e2Lean, e2Yaw, e2LT, e2LK, e2RT, e2RK, e2RA, e2RE, e2LA, e2LE, e2Head;
            var enemy1 = MakeDoctorDoom(0.96, out doomBlastScale, out e1Slide, out e1Hop, out e1Lean, out e1Yaw,
                out e1LT, out e1LK, out e1RT, out e1RK, out e1RA, out e1RE, out e1LA, out e1LE, out e1Head);
            var enemy2 = MakeRealisticEnemy(true, 0.90, out e2Slide, out e2Hop, out e2Lean, out e2Yaw,
                out e2LT, out e2LK, out e2RT, out e2RK, out e2RA, out e2RE, out e2LA, out e2LE, out e2Head);
            ((Transform3DGroup)enemy2.Transform).Children.Add(new TranslateTransform3D(-0.26, 0, 0));
            root.Children.Add(enemy1);
            root.Children.Add(enemy2);

            // Camera framed cleanly so storm clouds & raised Stormbreaker stay comfortably below the artist line!
            var hero = WrapViewport("Thor", root, widthPx: 152, heightPx: 44, fovDeg: 40.0, camDist: 10.2, lookY: 0.96, yawDeg: 78, pitchCam: 1.06);

            // ---- RICH ATMOSPHERIC 2D STORM BACKDROP behind Thor (clouds, sheet-lightning blooms, plasma forked bolts, rain & embers!) ----
            var stormBg = BuildThorStormLayer(hero, 152, 44);
            hero.Element.Children.Insert(0, stormBg);

            // ---- 2100ms 3-Action Focused Fight Cycle (36 keyframes/anim, zero clutter, heavy storm backdrop!) ----
            //   Action 1 (t~17%, a~1.05): Stormbreaker Heavy Cleave!
            //   Action 2 (t~50%, a~3.14): Mjolnir Lightning Blast vs. Doctor Doom's Emerald Sorcery!
            //   Action 3 (t~83%, a~5.24): God-of-Thunder Sky Slam & Ground Shockwave!
            int ms = 2100; int st = 36;
            Func<double, double, double, double> pulse = (a, center, width) => {
                double d = Math.Abs(Math.Atan2(Math.Sin(a - center), Math.Cos(a - center)));
                return d >= width ? 0.0 : Math.Pow(1.0 - d / width, 1.45);
            };
            Func<double, double> fCleave  = a => pulse(a, 1.05, 0.85);
            Func<double, double> fBlast   = a => pulse(a, 3.14, 0.88);
            Func<double, double> fSlam    = a => pulse(a, 5.24, 0.85);

            // Thor body motion: lunge cleave -> planted blast thrust -> leap slam landing!
            AddAnim(hero, thorShift, TranslateTransform3D.OffsetZProperty, a => -0.84 + 0.28 * fCleave(a) + 0.14 * fBlast(a) + 0.20 * fSlam(a), ms, 0, st);
            AddAnim(hero, thorHop, TranslateTransform3D.OffsetYProperty, a => 0.04 * fCleave(a) + 0.10 * fSlam(a), ms, 0, st);
            AddAnim(hero, torsoPitch, AxisAngleRotation3D.AngleProperty, a => 8 + 16 * fCleave(a) + 6 * fBlast(a) + 20 * fSlam(a), ms, 0, st);
            AddAnim(hero, torsoYaw, AxisAngleRotation3D.AngleProperty, a => 26 * fCleave(a) - 24 * fBlast(a) + 12 * fSlam(a), ms, 0, st);
            AddAnim(hero, headPitch, AxisAngleRotation3D.AngleProperty, a => -6 - 6 * fCleave(a) - 8 * fSlam(a), ms, 0, st);

            // Athletic combat stance legwork
            AddAnim(hero, lThigh, AxisAngleRotation3D.AngleProperty, a => -22 - 22 * fCleave(a) + 10 * fBlast(a) - 28 * fSlam(a), ms, 0, st);
            AddAnim(hero, rThigh, AxisAngleRotation3D.AngleProperty, a => 18 + 20 * fCleave(a) - 8 * fBlast(a) + 24 * fSlam(a), ms, 0, st);
            AddAnim(hero, lKnee, AxisAngleRotation3D.AngleProperty, a => 20 + 18 * fCleave(a) + 32 * fSlam(a), ms, 0, st);
            AddAnim(hero, rKnee, AxisAngleRotation3D.AngleProperty, a => 16 + 14 * fCleave(a) + 24 * fSlam(a), ms, 0, st);

            // Right arm (Stormbreaker): slashes cleanly forward/down on Cleave & slams on Sky Slam
            AddAnim(hero, rArm, AxisAngleRotation3D.AngleProperty, a => -112 + 54 * fCleave(a) - 22 * fBlast(a) + 46 * fSlam(a), ms, 0, st);
            AddAnim(hero, rElb, AxisAngleRotation3D.AngleProperty, a => -22 + 8 * fCleave(a) - 18 * fBlast(a) + 4 * fSlam(a), ms, 0, st);
            // Left arm (Mjolnir): aims level straight at Doom on Blast, braces on Cleave & Slam
            AddAnim(hero, lArm, AxisAngleRotation3D.AngleProperty, a => -78 + 16 * fCleave(a) - 16 * fBlast(a) + 22 * fSlam(a), ms, 0, st);
            AddAnim(hero, lElb, AxisAngleRotation3D.AngleProperty, a => -20 - 12 * fCleave(a) + 12 * fBlast(a) - 10 * fSlam(a), ms, 0, st);

            // Crimson cape whips hard in the raging thunder storm!
            AddAnim(hero, capeSwing, AxisAngleRotation3D.AngleProperty, a => 42 + 16 * Math.Sin(3 * a) + 14 * fCleave(a) + 18 * fSlam(a), ms, 0, st);

            // Weapon impact VFX
            AddAnim(hero, axeFlashScale, ScaleTransform3D.ScaleXProperty, a => 0.01 + 1.30 * fCleave(a), ms, 0, st);
            AddAnim(hero, axeFlashScale, ScaleTransform3D.ScaleYProperty, a => 0.01 + 1.30 * fCleave(a), ms, 0, st);
            AddAnim(hero, axeFlashScale, ScaleTransform3D.ScaleZProperty, a => 0.01 + 1.30 * fCleave(a), ms, 0, st);

            AddAnim(hero, hammerArcScale, ScaleTransform3D.ScaleXProperty, a => 0.01 + 1.15 * fSlam(a), ms, 0, st);
            AddAnim(hero, hammerArcScale, ScaleTransform3D.ScaleYProperty, a => 0.01 + 0.95 * fSlam(a), ms, 0, st);
            AddAnim(hero, hammerArcScale, ScaleTransform3D.ScaleZProperty, a => 0.01 + 0.95 * fSlam(a), ms, 0, st);

            // Slightly ease horizontal plasma beam width/length & lower right-arm windup slightly so nothing touches AC/DC!
            AddAnim(hero, hammerBoltScale, ScaleTransform3D.ScaleXProperty, a => 0.01 + 1.05 * fBlast(a), ms, 0, st);
            AddAnim(hero, hammerBoltScale, ScaleTransform3D.ScaleYProperty, a => 0.01 + 1.05 * fBlast(a), ms, 0, st);
            AddAnim(hero, hammerBoltScale, ScaleTransform3D.ScaleZProperty, a => 0.01 + 0.96 * fBlast(a), ms, 0, st);

            // Expanding ground shockwave ring on Cleave + Sky Slam!
            Func<double, double> fRing = a => Math.Max(fCleave(a) * 0.85, fSlam(a) * 1.55);
            AddAnim(hero, ringScale, ScaleTransform3D.ScaleXProperty, a => 0.01 + fRing(a), ms, 0, st);
            AddAnim(hero, ringScale, ScaleTransform3D.ScaleZProperty, a => 0.01 + fRing(a), ms, 0, st);

            // ---- DOCTOR DOOM (front rival: fires emerald sorcery on Action 2 -> blasted back on Actions 1 & 3!) ----
            AddAnim(hero, doomBlastScale, ScaleTransform3D.ScaleXProperty, a => 0.01 + 1.15 * fBlast(a), ms, 0, st);
            AddAnim(hero, doomBlastScale, ScaleTransform3D.ScaleYProperty, a => 0.01 + 1.15 * fBlast(a), ms, 0, st);
            AddAnim(hero, doomBlastScale, ScaleTransform3D.ScaleZProperty, a => 0.01 + 1.15 * fBlast(a), ms, 0, st);
            Func<double, double> e1Hit = a => Math.Max(fCleave(a), fSlam(a) * 0.90);
            AddAnim(hero, e1Slide, TranslateTransform3D.OffsetZProperty, a => 0.72 + 0.48 * e1Hit(a) + 0.06 * fBlast(a), ms, 0, st);
            AddAnim(hero, e1Hop, TranslateTransform3D.OffsetYProperty, a => 0.18 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1Lean, AxisAngleRotation3D.AngleProperty, a => -6 * fBlast(a) + 38 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1Yaw, AxisAngleRotation3D.AngleProperty, a => 24 * fCleave(a) - 18 * fBlast(a), ms, 0, st);
            AddAnim(hero, e1LT, AxisAngleRotation3D.AngleProperty, a => -16 - 32 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1LK, AxisAngleRotation3D.AngleProperty, a => 20 + 42 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1RT, AxisAngleRotation3D.AngleProperty, a => 14 + 22 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1RK, AxisAngleRotation3D.AngleProperty, a => 16 + 28 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1RA, AxisAngleRotation3D.AngleProperty, a => -64 - 24 * fBlast(a) + 52 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1RE, AxisAngleRotation3D.AngleProperty, a => -18 + 14 * fBlast(a) + 14 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1LA, AxisAngleRotation3D.AngleProperty, a => -40 - 32 * fCleave(a) + 38 * e1Hit(a), ms, 0, st);
            AddAnim(hero, e1LE, AxisAngleRotation3D.AngleProperty, a => -48 - 14 * fCleave(a), ms, 0, st);
            AddAnim(hero, e1Head, AxisAngleRotation3D.AngleProperty, a => -6 + 20 * e1Hit(a), ms, 0, st);

            // ---- ENEMY 2 (Heavy Doombot Spearman: hit airborne by Thunder Blast & Sky Slam!) ----
            Func<double, double> e2Hit = a => Math.Max(fBlast(a) * 0.95, fSlam(a));
            AddAnim(hero, e2Slide, TranslateTransform3D.OffsetZProperty, a => 1.24 + 0.50 * e2Hit(a) + 0.10 * fCleave(a), ms, 0, st);
            AddAnim(hero, e2Hop, TranslateTransform3D.OffsetYProperty, a => 0.24 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2Lean, AxisAngleRotation3D.AngleProperty, a => 44 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2Yaw, AxisAngleRotation3D.AngleProperty, a => 28 * fBlast(a) - 18 * fSlam(a), ms, 0, st);
            AddAnim(hero, e2LT, AxisAngleRotation3D.AngleProperty, a => -18 - 36 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2LK, AxisAngleRotation3D.AngleProperty, a => 18 + 48 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2RT, AxisAngleRotation3D.AngleProperty, a => 16 + 26 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2RK, AxisAngleRotation3D.AngleProperty, a => 14 + 32 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2RA, AxisAngleRotation3D.AngleProperty, a => -58 + 64 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2RE, AxisAngleRotation3D.AngleProperty, a => -26 + 18 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2LA, AxisAngleRotation3D.AngleProperty, a => -36 + 52 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2LE, AxisAngleRotation3D.AngleProperty, a => -40 + 20 * e2Hit(a), ms, 0, st);
            AddAnim(hero, e2Head, AxisAngleRotation3D.AngleProperty, a => -6 + 26 * e2Hit(a), ms, 0, st);

            return hero;
        }

        static void bodyAddSafe(Model3DGroup parent, Model3DGroup child) { parent.Children.Add(child); }

        // Painterly tapered branching plasma lightning bolt (4-pass bloom: outer corona -> cyan aura -> plasma -> hot white core!)
        static void DrawPlasmaBolt(DrawingContext dc, double x0, double y0, double x1, double y1, double baseWidth, double jitter, int seed)
        {
            var rng = new Random(seed);
            const int segs = 14;
            var pts = new Point[segs + 1];
            double dx = x1 - x0, dy = y1 - y0;
            double len = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
            double nx = -dy / len, ny = dx / len;
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                double env = Math.Sin(t * Math.PI);
                double off = (rng.NextDouble() * 2.0 - 1.0) * jitter * env;
                pts[i] = new Point(x0 + dx * t + nx * off, y0 + dy * t + ny * off);
            }
            // Generate 3-4 realistic forked sub-branches!
            var forks = new List<Point[]>();
            for (int f = 0; f < 4; f++)
            {
                int startIdx = 2 + rng.Next(segs - 4);
                var start = pts[startIdx];
                double side = f % 2 == 0 ? 1.0 : -1.0;
                double flen = len * (0.20 + rng.NextDouble() * 0.24);
                double fx = dx / len * 0.55 + nx * side * (0.55 + rng.NextDouble() * 0.35);
                double fy = dy / len * 0.55 + ny * side * (0.55 + rng.NextDouble() * 0.35);
                var fp = new Point[6];
                fp[0] = start;
                for (int k = 1; k < fp.Length; k++)
                {
                    double kt = (double)k / (fp.Length - 1);
                    double j = (rng.NextDouble() * 2.0 - 1.0) * jitter * 0.45 * kt;
                    fp[k] = new Point(start.X + fx * flen * kt + nx * j, start.Y + fy * flen * kt + ny * j);
                }
                forks.Add(fp);
            }
            Color[] cols = {
                Color.FromArgb(46, 32, 165, 255),
                Color.FromArgb(118, 70, 224, 255),
                Color.FromArgb(215, 165, 246, 255),
                Color.FromArgb(255, 255, 255, 255)
            };
            double[] mults = { 5.8, 2.8, 1.35, 0.52 };
            for (int pass = 0; pass < 4; pass++)
            {
                var br = new SolidColorBrush(cols[pass]);
                for (int i = 0; i < segs; i++)
                {
                    double taper = 1.0 - 0.35 * ((double)i / segs);
                    var pen = new Pen(br, Math.Max(0.8, baseWidth * mults[pass] * taper)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    dc.DrawLine(pen, pts[i], pts[i + 1]);
                }
                foreach (var fp in forks)
                {
                    for (int k = 0; k < fp.Length - 1; k++)
                    {
                        double ftaper = 0.55 * (1.0 - 0.65 * ((double)k / fp.Length));
                        var fpen = new Pen(br, Math.Max(0.5, baseWidth * mults[pass] * ftaper)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                        dc.DrawLine(fpen, fp[k], fp[k + 1]);
                    }
                }
            }
        }

        // Builds the rich volumetric storm-cloud, sheet-lightning, plasma-bolt & wind-rain layer BEHIND Thor!
        static Canvas BuildThorStormLayer(Hero3D hero, double vpW, double vpH)
        {
            var layer = new Canvas { Width = vpW, Height = vpH, IsHitTestVisible = false, ClipToBounds = true };
            Canvas.SetLeft(layer, -vpW / 2.0);
            Canvas.SetTop(layer, -vpH + 1.0);

            // 1. Billowing dark indigo-teal thunderclouds + internal sheet-lightning glow behind Thor!
            var cloudBrush = RenderTex(320, 128, dc =>
            {
                var rng = new Random(77);
                // Soft moody thundercloud banks on left/center behind Thor (fading smoothly transparent on right/edges)
                for (int i = 0; i < 16; i++)
                {
                    double cx = 18 + rng.NextDouble() * 170;
                    double cy = 10 + rng.NextDouble() * 58;
                    double rx = 28 + rng.NextDouble() * 44;
                    double ry = 14 + rng.NextDouble() * 24;
                    var cb = new RadialGradientBrush {
                        GradientStops = new GradientStopCollection {
                            new GradientStop(Color.FromArgb(145, 22, 36, 62), 0.0),
                            new GradientStop(Color.FromArgb(85, 16, 26, 48), 0.55),
                            new GradientStop(Color.FromArgb(0, 10, 16, 30), 1.0)
                        }
                    };
                    dc.DrawEllipse(cb, null, new Point(cx, cy), rx, ry);
                }
                // Warm-cyan sheet lightning glowing from deep inside the storm clouds!
                var glow = new RadialGradientBrush {
                    GradientStops = new GradientStopCollection {
                        new GradientStop(Color.FromArgb(155, 96, 225, 255), 0.0),
                        new GradientStop(Color.FromArgb(75, 42, 145, 240), 0.45),
                        new GradientStop(Color.FromArgb(0, 20, 60, 140), 1.0)
                    }
                };
                dc.DrawEllipse(glow, null, new Point(92, 52), 88, 52);
            });
            var cloudMat = ((ImageBrush)cloudBrush).Clone();
            var clouds = new System.Windows.Shapes.Rectangle { Width = vpW * 1.15, Height = vpH, Fill = cloudMat };
            var cloudShift = new TranslateTransform(-8, 0);
            clouds.RenderTransform = cloudShift;
            layer.Children.Add(clouds);

            // 2. Three layered painterly plasma-lightning sheet flashes (wide bloom + tapered forks — ZERO thin sticks!)
            var flashBrushes = new ImageBrush[3];
            int[] seeds = { 11, 29, 53 };
            double[,] spans = {
                { 56, 2, 118, 120 },
                { 22, 0,  86, 118 },
                { 90, 0, 150, 116 }
            };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var bt = RenderTex(320, 128, dc =>
                {
                    var halo = new RadialGradientBrush {
                        GradientStops = new GradientStopCollection {
                            new GradientStop(Color.FromArgb(140, 110, 238, 255), 0.0),
                            new GradientStop(Color.FromArgb(0, 30, 120, 255), 1.0)
                        }
                    };
                    dc.DrawEllipse(halo, null, new Point((spans[idx, 0] + spans[idx, 2]) * 0.5, 58), 64, 58);
                    DrawPlasmaBolt(dc, spans[idx, 0], spans[idx, 1], spans[idx, 2], spans[idx, 3], idx == 0 ? 4.4 : 3.6, 20.0, seeds[idx]);
                });
                var fb = bt.Clone();
                fb.Opacity = idx == 0 ? 0.85 : 0.45;
                layer.Children.Add(new System.Windows.Shapes.Rectangle { Width = vpW, Height = vpH, Fill = fb });
                flashBrushes[i] = fb;
            }

            // 3. Atmospheric diagonal storm rain streaks & electric cyan mist sparks drifting behind Thor!
            var rainBrush = RenderTex(320, 128, dc =>
            {
                var rng = new Random(91);
                for (int i = 0; i < 34; i++)
                {
                    double rx = rng.NextDouble() * 230;
                    double ry = rng.NextDouble() * 124;
                    double len = 10 + rng.NextDouble() * 18;
                    var rp = new Pen(new SolidColorBrush(Color.FromArgb((byte)(55 + rng.Next(80)), 170, 230, 255)), 1.0 + rng.NextDouble() * 0.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    dc.DrawLine(rp, new Point(rx, ry), new Point(rx - len * 0.55, ry + len));
                }
                for (int i = 0; i < 16; i++)
                {
                    double sx = 14 + rng.NextDouble() * 155;
                    double sy = 20 + rng.NextDouble() * 98;
                    double sr = 1.6 + rng.NextDouble() * 2.4;
                    var sb = new RadialGradientBrush {
                        GradientStops = new GradientStopCollection {
                            new GradientStop(Color.FromArgb(245, 230, 252, 255), 0.0),
                            new GradientStop(Color.FromArgb(0, 60, 210, 255), 1.0)
                        }
                    };
                    dc.DrawEllipse(sb, null, new Point(sx, sy), sr, sr);
                }
            });
            var rainMat = rainBrush.Clone(); rainMat.Opacity = 0.75;
            var rain1 = new System.Windows.Shapes.Rectangle { Width = vpW, Height = vpH, Fill = rainMat };
            var r1t = new TranslateTransform(0, 0); rain1.RenderTransform = r1t;
            layer.Children.Add(rain1);

            // Bind rich living storm animations directly onto Animatable brushes/transforms!
            int ms = 2100; int st = 36;
            AddAnim(hero, cloudShift, TranslateTransform.XProperty, a => -8 + 8 * Math.Sin(a), ms * 2, 0, 24);
            AddAnim(hero, cloudMat, Brush.OpacityProperty, a => 0.70 + 0.28 * Math.Pow((1 + Math.Sin(a * 3)) * 0.5, 2), ms, 0, st);
            AddAnim(hero, flashBrushes[0], Brush.OpacityProperty, a => 0.28 + 0.72 * Math.Pow((1 + Math.Sin(a * 2.0 + 0.2)) * 0.5, 2.2), ms, 0, st);
            AddAnim(hero, flashBrushes[1], Brush.OpacityProperty, a => 0.14 + 0.86 * Math.Pow((1 + Math.Sin(a * 3.0 + 2.1)) * 0.5, 3.0), ms, 0, st);
            AddAnim(hero, flashBrushes[2], Brush.OpacityProperty, a => 0.18 + 0.82 * Math.Pow((1 + Math.Sin(a * 3.0 + 4.3)) * 0.5, 2.6), ms, 0, st);
            AddAnim(hero, r1t, TranslateTransform.XProperty, a => 4 - 8 * (a / (2 * Math.PI)), 900, 0, 12);
            AddAnim(hero, r1t, TranslateTransform.YProperty, a => -6 + 10 * (a / (2 * Math.PI)), 900, 0, 12);
            AddAnim(hero, rainMat, Brush.OpacityProperty, a => 0.55 + 0.35 * Math.Sin(a * 2), 1400, 0, 18);
            return layer;
        }

        public static Hero3D[] BuildAll()
        {
            return new[]
            {
                BuildIronMan(),
                BuildSpiderMan(),
                BuildMoonKnight(),
                BuildBatman(),
                BuildThor(),
            };
        }
    }
}
