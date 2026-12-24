using System;
using System.Linq;
using OpenTK;
using System.Collections.Generic;

namespace GLFrameworkEngine
{
    public class RevertableDelPointCollection : IRevertable
    {
        private List<PointInfo> Points = new List<PointInfo>();

        public RevertableDelPointCollection(List<RenderablePathPoint> points)
        {
            foreach (var point in points)
            {
                Points.Add(new PointInfo(point));

                //Revert all the parent/children values too
                foreach (var parent in point.Parents)
                    Points.Add(new PointInfo(parent));
                foreach (var child in point.Children)
                    Points.Add(new PointInfo(child));
            }
        }

        public IRevertable Revert()
        {
            var missing = Points.Where(x => !x.ParentPath.PathPoints.Contains(x.Point))
                                .GroupBy(x => x.Point).Select(x => x.First())
                                .OrderBy(x => x.Index).ToList();

            foreach (var info in Points)
            {
                info.Point.Parents.Clear();
                info.Point.Children.Clear();
            }
            //Add all the points before connecting them, so callbacks see the complete path
            foreach (var info in missing)
                info.ParentPath.InsertPoint(info.Point, info.Index);

            foreach (var info in Points)
            {
                info.Point.Parents.Clear();
                info.Point.Children.Clear();

                foreach (var parent in info.Parents)
                    info.Point.Parents.Add(parent);
                foreach (var child in info.Children)
                    info.Point.Children.Add(child);
            }

            foreach (var info in missing)
            {
                info.ParentPath.PointAddedCallback?.Invoke(info.Point, EventArgs.Empty);
                info.ParentPath.OnPointAdded(info.Point);
                info.Point.IsSelected = true;
            }

            //Only the points which were removed get removed again on redo
            return new RevertableAddPointCollection(missing.Select(x => x.Point).ToList());
        }

        public class PointInfo
        {
            public RenderablePathPoint Point;
            public RenderablePath ParentPath;
            public List<RenderablePathPoint> Children = new List<RenderablePathPoint>();
            public List<RenderablePathPoint> Parents = new List<RenderablePathPoint>();

            public int Index { get; set; }

            public PointInfo(RenderablePathPoint point)
            {
                Index = point.ParentPath.PathPoints.IndexOf(point);

                ParentPath = point.ParentPath;
                Point = point;
                foreach (var child in point.Children)
                    Children.Add(child);
                foreach (var parent in point.Parents)
                    Parents.Add(parent);
            }
        }
    }

    public class RevertableTransformPointCollection : IRevertable
    {
        private List<PointInfo> Points = new List<PointInfo>();

        public RevertableTransformPointCollection(List<RenderablePathPoint> points)
        {
            foreach (var point in points)
                Points.Add(new PointInfo(point));
        }

        public IRevertable Revert()
        {
            var infos = new List<RenderablePathPoint>();
            foreach (var info in Points)
            {
                info.Point.Transform.Position = info.position;
                info.Point.Transform.Rotation = info.rotation;
                info.Point.Transform.Scale = info.scale;

                infos.Add(info.Point);
            }

            return new RevertableDelPointCollection(infos);
        }

        public class PointInfo
        {
            public RenderablePathPoint Point;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;

            public PointInfo(RenderablePathPoint point)
            {
                Point = point;
                position = point.Transform.Position;
                scale = point.Transform.Scale;
                rotation = point.Transform.Rotation;
            }
        }
    }

    public class RevertableParentChildCollection : IRevertable
    {
        private List<PointInfo> Points = new List<PointInfo>();

        public RevertableParentChildCollection(RenderablePathPoint point)
        {
            Points.Add(new PointInfo(point));
        }

        public RevertableParentChildCollection(List<PointInfo> points)
        {
            Points = points.ToList();
        }

        public RevertableParentChildCollection(List<RenderablePathPoint> points)
        {
            foreach (var point in points)
                Points.Add(new PointInfo(point));
        }

        public IRevertable Revert()
        {
            var infos = Points.Select(x => new PointInfo(x.Point)).ToList();

            foreach (var info in Points)
                info.Revert();

            foreach (var path in Points.Select(x => x.ParentPath).Distinct())
                path.OnConnectionsChanged();

            return new RevertableParentChildCollection(infos);
        }

        public class PointInfo
        {
            public RenderablePath ParentPath;
            public RenderablePathPoint Point;
            public List<RenderablePathPoint> Children = new List<RenderablePathPoint>();
            public List<RenderablePathPoint> Parents = new List<RenderablePathPoint>();

            public PointInfo(RenderablePathPoint point)
            {
                ParentPath = point.ParentPath;
                Point = point;
                foreach (var child in point.Children)
                    Children.Add(child);
                foreach (var parent in point.Parents)
                    Parents.Add(parent);
            }

            public void Revert()
            {
                foreach (var point in ParentPath.PathPoints)
                {
                    if (point.Children.Contains(Point))
                        point.Children.Remove(Point);
                    if (point.Parents.Contains(Point))
                        point.Parents.Remove(Point);
                }
                Point.Children.Clear();
                Point.Parents.Clear();

                //Re connect the point's children and points
                foreach (var parent in Parents)
                    parent.AddChild(Point);

                foreach (var child in Children)
                    Point.AddChild(child);

            }
        }
    }

    public class RevertableConnectPointCollection : IRevertable
    {
        private List<PointInfo> Points = new List<PointInfo>();
        private PointInfo TargetPoint;

        public RevertableConnectPointCollection(RenderablePathPoint point, RenderablePathPoint target)
        {
            TargetPoint = new PointInfo(target);
            Points.Add(new PointInfo(point));
        }

        public RevertableConnectPointCollection(List<RenderablePathPoint> points, RenderablePathPoint target)
        {
            TargetPoint = new PointInfo(target);
            foreach (var point in points)
                Points.Add(new PointInfo(point));
        }

        public IRevertable Revert()
        {
            var infos = new List<RenderablePathPoint>();
            var point = TargetPoint.Point;

            //Re add the hovered target point
            if (!TargetPoint.ParentPath.PathPoints.Contains(point))
                TargetPoint.ParentPath.InsertPoint(point, TargetPoint.Index);

            TargetPoint.Revert();

            //Remove all the hovered points from the target's children
            foreach (var info in Points)
            {
                info.Revert();
                infos.Add(info.Point);
            }

            TargetPoint.ParentPath.PointAddedCallback?.Invoke(point, EventArgs.Empty);
            TargetPoint.ParentPath.OnPointAdded(point);

            return new RevertableMergePoint(infos, point);
        }

        public class PointInfo
        {
            public RenderablePath ParentPath;
            public RenderablePathPoint Point;
            public List<RenderablePathPoint> Children = new List<RenderablePathPoint>();
            public List<RenderablePathPoint> Parents = new List<RenderablePathPoint>();
            public int Index;

            public PointInfo(RenderablePathPoint point)
            {
                ParentPath = point.ParentPath;
                Point = point;
                Index = ParentPath.PathPoints.IndexOf(point);
                foreach (var child in point.Children)
                    Children.Add(child);
                foreach (var parent in point.Parents)
                    Parents.Add(parent);
            }

            public void Revert()
            {
                foreach (var point in ParentPath.PathPoints)
                {
                    if (point.Children.Contains(Point))
                        point.Children.Remove(Point);
                    if (point.Parents.Contains(Point))
                        point.Parents.Remove(Point);
                }
                Point.Children.Clear();
                Point.Parents.Clear();

                //Re connect the point's children and points
                foreach (var parent in Parents)
                    if (!parent.Children.Contains(Point))
                        parent.AddChild(Point);

                foreach (var child in Children)
                    if (!Point.Children.Contains(child))
                        Point.AddChild(child);
            }
        }
    }

    /// <summary>
    /// Redoes a point merge.
    /// </summary>
    public class RevertableMergePoint : IRevertable
    {
        private List<RenderablePathPoint> Points;
        private RenderablePathPoint Removed;

        public RevertableMergePoint(List<RenderablePathPoint> points, RenderablePathPoint removed)
        {
            Points = points;
            Removed = removed;
        }

        public IRevertable Revert()
        {
            var revert = new RevertableConnectPointCollection(Points, Removed);
            foreach (var point in Points)
                Removed.ConnectToPoint(point);
            return revert;
        }
    }

    public class RevertableAddPointCollection : IRevertable
    {
        private List<PointInfo> Points = new List<PointInfo>();

        public RevertableAddPointCollection(RenderablePathPoint point)
        {
            Points.Add(new PointInfo(point));
        }

        public RevertableAddPointCollection(List<RenderablePathPoint> points)
        {
            foreach (var point in points)
                Points.Add(new PointInfo(point));
        }

        public IRevertable Revert()
        {
            var infos = new List<RenderablePathPoint>();
            foreach (var info in Points)
                infos.Add(info.Point);

            var revert = new RevertableDelPointCollection(infos);
            foreach (var info in Points) 
                info.ParentPath.RemovePoint(info.Point);

            if (Points.Count > 0)
            {
                var path = Points[0].ParentPath;
                path.RemovedSelectedCallback?.Invoke(path, EventArgs.Empty);
            }

            GLContext.ActiveContext.TransformTools.Clear();

            return revert;
        }

        public class PointInfo
        {
            public RenderablePathPoint Point;
            public RenderablePath ParentPath;
            public List<RenderablePathPoint> Children = new List<RenderablePathPoint>();
            public List<RenderablePathPoint> Parents = new List<RenderablePathPoint>();

            public PointInfo(RenderablePathPoint point)
            {
                ParentPath = point.ParentPath;
                Point = point;
                foreach (var child in point.Children)
                    Children.Add(child);
                foreach (var parent in point.Parents)
                    Parents.Add(parent);
            }
        }
    }
}
