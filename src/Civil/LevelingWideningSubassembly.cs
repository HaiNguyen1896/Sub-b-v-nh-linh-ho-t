using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.Runtime;
using BuVenhMoRong.Core;

namespace BuVenhMoRong.Civil
{
    /// <summary>Bù vênh đường cũ + cạp mở rộng. Tên lớp này được ghi trong .atc và trong bản vẽ: không đổi.</summary>
    public class LevelingWideningSubassembly : SubassemblyBase
    {
        private const string Src = "BuVenhMoRong";
        private const string EgTarget = "EG_Surface", OldEdge = "OldRoadEdge", NewEdge = "NewRoadEdge", EdgeZ = "CaoDoMep";
        private const int LeftSide = 1;

        protected override void OnGetLogicalNames(CorridorState cs)
        {
            void Target(string name, string display, ParamLogicalNameType type) =>
                cs.ParamsLong.Add(name, (int)type).DisplayName = display;
            Target(EgTarget, "Bề mặt đường cũ / tự nhiên", ParamLogicalNameType.Surface);
            Target(OldEdge, "Mép mặt đường cũ", ParamLogicalNameType.OffsetTarget);
            Target(NewEdge, "Mép mặt đường mới (Chạy BIM: mép ngoài cùng)", ParamLogicalNameType.OffsetTarget);
            // Chạy BIM
            Target(EdgeZ, "Chạy BIM: cao độ mép mặt đường", ParamLogicalNameType.ElevationTarget);
            for (int i = 0; i < BimLayout.Slots; i++)
                Target(BimLayout.TargetName(i), $"Chạy BIM: ranh cấp {i + 1}", ParamLogicalNameType.OffsetTarget);
        }

        protected override void OnGetInputParameters(CorridorState cs)
        {
            cs.ParamsLong.Add("Side", 0);
            var def = new SectionSpec();
            foreach (var p in ParamCatalog.All)
                if (p.IsLong) cs.ParamsLong.Add(p.Name, (int)p.Get(def));
                else cs.ParamsDouble.Add(p.Name, p.Get(def));
            cs.ParamsString.Add(ParamCatalog.LevelsParam, def.Levels.ToJson());
        }

        protected override void OnDraw(CorridorState cs)
        {
            var spec = ReadSpec(cs);
            int side = Try(() => cs.ParamsLong["Side"].Value, 0);
            double flip = side == LeftSide ? -1 : 1;

            // Chạy BIM: bề rộng thực của từng ranh (target, không có thì số nhập; 0 = không dùng)
            var ranh = spec.Layout.Widths();

            Pwl eg;
            if (cs.Mode == CorridorMode.Layout)
            {
                if (spec.Bim) spec.WOld = BimLayout.OldExtent(spec.Layout.Resolve(ranh, spec.WNew, null));
                eg = Leveling.PreviewGround(spec);
            }
            else
            {
                bool offsetBaseline = cs.CurrentAlignmentIsOffsetAlignment && cs.CurrentAssemblyOffsetIsFixed;
                var alignId = offsetBaseline ? cs.CurrentBaselineId : cs.CurrentAlignmentId;
                double off0 = cs.CurrentOffset + (offsetBaseline ? cs.CurrentAssemblyFixedOffset : 0);
                double z0 = cs.CurrentElevation + (offsetBaseline ? cs.CurrentAssemblyFixedElevation : 0);
                double station = cs.CurrentStation;

                var tm = HostApplicationServices.WorkingDatabase.TransactionManager;
                var align = (Alignment)tm.GetObject(alignId, OpenMode.ForRead);

                spec.WNew = TargetWidth(cs, NewEdge, alignId, station, off0, flip, side) ?? spec.WNew;
                if (spec.Bim)
                {
                    for (int i = 0; i < BimLayout.Slots; i++)
                        ranh[i] = TargetWidth(cs, BimLayout.TargetName(i), alignId, station, off0, flip, side, warn: false) ?? ranh[i];
                    // Dốc mặt đường: từ cao độ tim (đường đỏ) tới cao độ mép mặt đường
                    double? zEdge = TargetElevation(cs, EdgeZ, alignId, station, side);
                    if (zEdge != null && spec.WNew > 0.01) spec.Slope = (zEdge.Value - z0) / spec.WNew;
                }
                else spec.WOld = TargetWidth(cs, OldEdge, alignId, station, off0, flip, side) ?? spec.WOld;

                var egId = Try(() => cs.ParamsSurface[EgTarget].Value, ObjectId.Null);
                if (egId.IsNull)
                {
                    cs.RecordError(CorridorError.LogicalNameNotFound, CorridorErrorLevel.Severe,
                        "Chưa gán bề mặt đường cũ / tự nhiên (EG_Surface)", Src, true);
                    eg = null;
                }
                else
                {
                    var surface = (Autodesk.Civil.DatabaseServices.Surface)tm.GetObject(egId, OpenMode.ForRead);
                    eg = EgSampler.Sample(cs, surface, align, station, off0, z0, flip,
                        spec.WNew, spec.Verge ? spec.ShoulderWidth + spec.SearchWidth : 1.0, spec.StepScan);
                }
            }

            var bad = spec.Validate();
            if (bad != null)
            {
                cs.RecordError(CorridorError.ValueInABadPosition, CorridorErrorLevel.Severe, bad, Src, true);
                return;
            }

            var notes = new List<string>();
            var result = spec.Bim
                ? SectionBuilder.BuildBim(spec, spec.Layout.Resolve(ranh, spec.WNew, notes), eg)
                : SectionBuilder.Build(spec, eg);
            if (cs.Mode != CorridorMode.Layout)
                foreach (var w in notes.Concat(result.Warnings)) Warn(cs, CorridorError.NoLinkIntersectFound, w);
            Emit(cs, new SectionGraph(result), flip);
        }

        private static SectionSpec ReadSpec(CorridorState cs)
        {
            var s = new SectionSpec();
            foreach (var p in ParamCatalog.All)
                p.Set(s, p.IsLong
                    ? Try(() => cs.ParamsLong[p.Name].Value, (int)p.Get(s))
                    : Try(() => cs.ParamsDouble[p.Name].Value, p.Get(s)));
            // subassembly chèn bằng bản cũ không có tham số bảng cấp: dùng bảng mặc định
            string json = Try(() => cs.ParamsString[ParamCatalog.LevelsParam].Value, null);
            try { s.Levels = LevelingTable.FromJson(json); }
            catch (System.Exception ex)
            {
                cs.RecordError(CorridorError.ValueInABadPosition, CorridorErrorLevel.Severe,
                    $"Tham số {ParamCatalog.LevelsParam} hỏng ({ex.Message}); sửa lại bằng BVM_CAUHINH", Src, true);
                s.Levels = new LevelingTable();   // bảng rỗng: Validate báo lỗi, không dựng hình
            }
            return s;
        }

        /// <summary>Khoảng cách từ điểm gắn ra target; null khi không gán hoặc target nằm sai phía.</summary>
        private static double? TargetWidth(CorridorState cs, string name, ObjectId alignId, double station,
            double off0, double flip, int side, bool warn = true)
        {
            var target = Try(() => cs.ParamsOffsetTarget[name].Value, null);
            if (target == null) return null;
            double offset;
            try
            {
                double x = 0, y = 0;
                offset = target.GetDistanceToAlignment(alignId, station,
                    side == LeftSide ? AlignmentSide.Left : AlignmentSide.Right, ref x, ref y);
            }
            catch (System.Exception)
            {
                // ranh BIM: polyline kết thúc trước cọc này là bình thường, không cảnh báo
                if (warn) Warn(cs, CorridorError.LogicalNameNotFound, $"Target {name} không cắt mặt cắt này, dùng bề rộng mặc định");
                return null;
            }
            double w = flip * (offset - off0);
            if (w >= 0) return w;
            Warn(cs, CorridorError.ValueInABadPosition, $"Target {name} nằm sai phía so với tim, dùng bề rộng mặc định");
            return null;
        }

        /// <summary>Cao độ tuyệt đối của target cao độ tại cọc; null khi không gán hoặc không cắt mặt cắt.</summary>
        private static double? TargetElevation(CorridorState cs, string name, ObjectId alignId, double station, int side)
        {
            var target = Try(() => cs.ParamsElevationTarget[name].Value, null);
            if (target == null) return null;
            try { return target.GetElevation(alignId, station, side == LeftSide ? AlignmentSide.Left : AlignmentSide.Right); }
            catch (System.Exception)
            {
                Warn(cs, CorridorError.LogicalNameNotFound, $"Target {name} không cắt mặt cắt này, dùng dốc ngang Slope");
                return null;
            }
        }

        private static void Emit(
CorridorState cs, SectionGraph g, double flip)
        {
            var pts = g.Nodes.Select(n => n.Codes.Count == 0
                ? cs.Points.Add(flip * n.P.X, n.P.Y, "")
                : cs.Points.Add(flip * n.P.X, n.P.Y, n.Codes.ToArray())).ToArray();
            var links = g.Edges.Select(e =>
            {
                var ends = new IPoint[] { pts[e.A], pts[e.B] };
                return e.Codes.Count == 0 ? cs.Links.Add(ends, "") : cs.Links.Add(ends, e.Codes.ToArray());
            }).ToArray();
            foreach (var (code, edges) in g.Shapes)
                cs.Shapes.Add(edges.Select(i => links[i]).ToArray(), code);
        }

        private static void Warn(CorridorState cs, CorridorError code, string msg) =>
            cs.RecordError(code, CorridorErrorLevel.AsWarning, msg, Src, true);

        // Bộ sưu tập tham số của Civil ném exception khi tên không tồn tại / chưa gán.
        private static T Try<T>(Func<T> f, T fallback)
        {
            try { return f(); } catch (System.Exception) { return fallback; }
        }
    }
}
