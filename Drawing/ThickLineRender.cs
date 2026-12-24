using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL;

namespace GLFrameworkEngine
{
    public class ThickLineRender : LineRender
    {
        public ThickLineRender() : base(PrimitiveType.Triangles)
        {
        }

        /// <summary>
        /// Draws lines in the current shader with a width in screen pixels.
        /// Points are line pairs, or a single strip.
        /// </summary>
        public void Draw(GLContext context, List<Vector3> points, bool isStrip, float width)
        {
            var mtx = context.Camera.ModelMatrix * context.Camera.ViewProjectionMatrix;
            float halfWidth = context.Width * 0.5f;
            float halfHeight = context.Height * 0.5f;
            float radius = width * 0.5f;

            //Vertices are placed in clip space directly, to keep the same width at any distance
            var vertices = new List<Vector3>();
            for (int i = 0; i + 1 < points.Count; i += isStrip ? 1 : 2)
            {
                var start = Vector4.Transform(new Vector4(points[i], 1), mtx);
                var end = Vector4.Transform(new Vector4(points[i + 1], 1), mtx);

                //Cut off the part behind the near plane
                float startDistance = start.Z + start.W;
                float endDistance = end.Z + end.W;
                if (startDistance < 0 && endDistance < 0)
                    continue;

                if (startDistance < 0)
                    start = Vector4.Lerp(start, end, startDistance / (startDistance - endDistance));
                else if (endDistance < 0)
                    end = Vector4.Lerp(end, start, endDistance / (endDistance - startDistance));

                if (start.W <= 0 || end.W <= 0)
                    continue;

                var a = start.Xyz / start.W;
                var b = end.Xyz / end.W;

                var direction = new Vector2((b.X - a.X) * halfWidth, (b.Y - a.Y) * halfHeight);
                direction = direction.LengthSquared > 0 ? direction.Normalized() : Vector2.UnitX;

                var along = new Vector3(direction.X * radius / halfWidth, direction.Y * radius / halfHeight, 0);
                var side = new Vector3(-direction.Y * radius / halfWidth, direction.X * radius / halfHeight, 0);

                //Extend the ends so there are no gaps at the corners
                a -= along;
                b += along;

                vertices.AddRange(new Vector3[] { a + side, a - side, b + side, b + side, a - side, b - side });
            }

            if (vertices.Count == 0)
                return;

            var identity = Matrix4.Identity;
            context.CurrentShader.SetMatrix4x4("mtxMdl", ref identity);
            context.CurrentShader.SetMatrix4x4("mtxCam", ref identity);

            bool cullFace = GL.IsEnabled(EnableCap.CullFace);
            GL.Disable(EnableCap.CullFace);

            Draw(context, vertices, new List<Vector4>(), true);

            if (cullFace)
                GL.Enable(EnableCap.CullFace);
        }
    }
}
