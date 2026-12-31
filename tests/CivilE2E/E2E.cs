using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using BuVenhMoRong.Civil;
using BuVenhMoRong.Core;

[assembly: CommandClass(typeof(CivilE2E.Cmd))]

namespace CivilE2E
{
    /// <summary>Dựng corridor thật rồi đối chiếu diện tích từng shape. Chạy bằng tests/run-e2e.ps1.</summary>
    public class Cmd
    {
        private static readonly string Out = Environment.GetEnvironmentVariable("BVM_OUT") ?? Path.GetDirectoryName(typeof(Cmd).Assembly.Location);
        private static readonly string Dll = Environment.GetEnvironmentVariable("BVM_DLL") ?? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Cmd).Assembly.Location), "..", "bin", "BuVenhMoRong.dll"));
        private readonly List<string> _log = new();
        private int _ok, _bad;
        private void Log(string s) { _log.Add(s); File.WriteAllLines(Path.Combine(Out, "report.txt"), _log); }
        private void Check(string what, bool ok, string detail = "")
        { if (ok) _ok++; else _bad++; if (!ok || detail != "") Log((ok ? "  đạt  " : "  SAI  ") + what + "  " + detail); }

        // Mặt đường cũ: tim lún tăng dần theo lý trình; bên phải là mái đắp cũ, bên trái là địa hình cao.
        private const double Z = 10;
        private static double Dip(double st) => -0.05 + 0.65 * st / 200;
        private static (double o, double z)[] Section(double st) => new[]
        {
            (-45, Z + 6), (-8.0, Z + 1.5), (-3.5, Z - 0.24), (0, Z - 0.12 - Dip(st)),
            (3.5, Z - 0.24), (8.0, Z - 3.24), (45, Z - 3.4)
        };

        [CommandMethod("BVM_E2E")]
        public void Run()
        {
            try { Body(); }
            catch (System.Exception ex) { _bad++; Log("LỖI: " + ex); }
            Log($"KẾT QUẢ: {_ok} đạt, {_bad} sai");
            Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage($"\n{_ok} đạt, {_bad} sai. Báo cáo: {Path.Combine(Out, "report.txt")}\n");
        }

        private void Body()
        {
            var db = HostApplicationServices.WorkingDatabase;
            var civ = CivilApplication.ActiveDocument;
            ObjectId alId, prId, surfId, edgeR, edgeL, ranhR, ranhL, asmId, corId;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var pl = new Autodesk.AutoCAD.DatabaseServices.Polyline();
                pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(200, 0), 0, 0, 0);
                ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                var st = civ.Styles;
                ObjectId alStyle = st.AlignmentStyles[0], alSet = st.LabelSetStyles.AlignmentLabelSetStyles[0], layer = db.LayerZero;
                alId = Alignment.Create(civ, new PolylineOptions { PlineId = pl.ObjectId, AddCurvesBetweenTangents = false, EraseExistingEntities = true },
                    "Tuyến thử", ObjectId.Null, layer, alStyle, alSet);
                prId = Profile.CreateByLayout("Đường đỏ", alId, layer, st.ProfileStyles[0], st.LabelSetStyles.ProfileLabelSetStyles[0]);
                var pr = (Profile)tr.GetObject(prId, OpenMode.ForWrite);
                pr.Entities.AddFixedTangent(new Point2d(0, Z), new Point2d(200, Z));

                surfId = TinSurface.Create("EG", st.SurfaceStyles[0]);
                var pts = new Point3dCollection();
                for (int s = 0; s <= 200; s += 10) foreach (var (o, z) in Section(s)) pts.Add(new Point3d(s, -o, z));
                ((TinSurface)tr.GetObject(surfId, OpenMode.ForWrite)).AddVertices(pts);

                edgeR = Alignment.CreateOffsetAlignment("Mép mới P", alId, 6.0, alStyle);
                edgeL = Alignment.CreateOffsetAlignment("Mép mới T", alId, -6.0, alStyle);
                ranhR = Alignment.CreateOffsetAlignment("Ranh P", alId, 2.0, alStyle);
                ranhL = Alignment.CreateOffsetAlignment("Ranh T", alId, -2.0, alStyle);
                asmId = civ.AssemblyCollection.Add("MC mở rộng", AssemblyType.Other, new Point3d(0, -100, 0));
                tr.Commit();
            }

            foreach (bool left in new[] { false, true })
            {
                var id = SubassemblyImporter.Import(db, Dll, left, new Point3d(0, -100, 0), asmId);
                using var tr = db.TransactionManager.StartTransaction();
                var sub = (Subassembly)tr.GetObject(id, OpenMode.ForRead);
                Log($"Subassembly '{sub.Name}': {sub.Points.Count} điểm, {sub.Links.Count} link, {sub.Shapes.Count} shape; Side={sub.ParamsLong["Side"].Value}; {sub.GeometryGenerator.ProjectOrAssemblyName}");
                Check("xem trước trong Assembly có shape", sub.Shapes.Count >= 8, $"{sub.Shapes.Count}");
                Check("tham số đủ", ParamCatalog.All.All(p => p.IsLong || Math.Abs(sub.ParamsDouble[p.Name].Value - p.Get(new SectionSpec())) < 1e-9));
                tr.Commit();
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                corId = civ.CorridorCollection.Add("COR");
                var cor = (Corridor)tr.GetObject(corId, OpenMode.ForWrite);
                var reg = cor.Baselines.Add("BL", alId, prId).BaselineRegions.Add("RG", asmId, 0, 200);
                for (int s = 10; s < 200; s += 10) { try { reg.AddStation(s, "thử"); } catch (System.Exception) { } }
                var targets = reg.GetTargets();
                foreach (SubassemblyTargetInfo t in targets)
                {
                    bool lf = t.SubassemblyName.Contains("Trái");
                    Log($"Target: {t.SubassemblyName} / {t.LogicalName} / {t.DisplayName} / {t.TargetType}");
                    if (t.LogicalName == "EG_Surface" || t.TargetType == SubassemblyLogicalNameType.Surface) t.TargetIds = new ObjectIdCollection { surfId };
                    else if (t.LogicalName.Contains("New") || t.DisplayName.Contains("mới")) t.TargetIds = new ObjectIdCollection { lf ? edgeL : edgeR };
                }
                Check("28 target (14 mỗi bên)", targets.Count == 28, $"{targets.Count}");
                reg.SetTargets(targets);
                cor.Rebuild();
                tr.Commit();
            }
            Compare(db, corId, "mặc định", new SectionSpec());

            // Ghi thông số như BVM_CAUHINH rồi rebuild
            var edited = new SectionSpec { HL1 = 0.15, Verge = true, ShoulderWidth = 0.5 };   // bật lề + taluy (mặc định tắt)
            edited.Levels.Tiers.RemoveAt(1);                 // bỏ cấp bù vênh HHBR
            edited.Levels.Tiers[1].Layers[0].H = 0.08;       // HHBR nguyên dày 8 cm
            using (Application.DocumentManager.MdiActiveDocument.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = SubassemblyParams.Collect(tr, asmId);
                Check("tìm được 2 subassembly trong Assembly", ids.Count == 2, $"{ids.Count}");
                foreach (var id in ids)
                {
                    var sub = (Subassembly)tr.GetObject(id, OpenMode.ForWrite);
                    var miss = SubassemblyParams.Write(sub, edited);
                    Check("ghi đủ tham số", miss.Count == 0, string.Join(", ", miss));
                    Check("đọc lại thông số", Math.Abs(SubassemblyParams.Read(sub).HL1 - 0.15) < 1e-12
                        && SubassemblyParams.Read(sub).Levels.ToJson() == edited.Levels.ToJson());
                }
                ((Corridor)tr.GetObject(corId, OpenMode.ForWrite)).Rebuild();
                tr.Commit();
            }
            Compare(db, corId, "đã sửa thông số", edited);

            // Chạy BIM: ranh 1 theo target (offset alignment 2 m), ranh 2 theo số 3.5 m; thứ tự cấp lộn xộn, ngoài cùng là cạp
            var bim = new SectionSpec { Bim = true };
            bim.Layout.X[0] = 0; bim.Layout.Kind[0] = 3;     // bề rộng lấy từ target Ranh_01
            bim.Layout.X[1] = 3.5; bim.Layout.Kind[1] = 1;
            bim.Layout.KindEdge = BimLayout.NewWork;
            using (Application.DocumentManager.MdiActiveDocument.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in SubassemblyParams.Collect(tr, asmId))
                {
                    var miss = SubassemblyParams.Write((Subassembly)tr.GetObject(id, OpenMode.ForWrite), bim);
                    Check("ghi đủ tham số BIM", miss.Count == 0, string.Join(", ", miss));
                }
                var cor = (Corridor)tr.GetObject(corId, OpenMode.ForWrite);
                var reg = cor.Baselines[0].BaselineRegions[0];
                var targets = reg.GetTargets();
                int set = 0;
                foreach (SubassemblyTargetInfo t in targets)
                    if (t.LogicalName == BimLayout.TargetName(0)) { t.TargetIds = new ObjectIdCollection { t.SubassemblyName.Contains("Trái") ? ranhL : ranhR }; set++; }
                Check("gán target Ranh_01 hai bên", set == 2, $"{set}");
                reg.SetTargets(targets);
                cor.Rebuild();
                tr.Commit();
            }
            Compare(db, corId, "Chạy BIM", bim, 2.0);

            db.SaveAs(Path.Combine(Out, "BuVenhMoRong_mau.dwg"), DwgVersion.Current);
        }

        /// <param name="ranh1">Chạy BIM: bề rộng của target Ranh_01 (null = không gán).</param>
        private void Compare(Database db, ObjectId corId, string title, SectionSpec baseSpec, double? ranh1 = null)
        {
            using var tr = db.TransactionManager.StartTransaction();
            var bl = ((Corridor)tr.GetObject(corId, OpenMode.ForRead)).Baselines[0];
            var stations = bl.SortedStations().Where(s => Math.Abs(s / 10 - Math.Round(s / 10)) < 1e-6).ToList();
            var codes = ShapeCodes.All(baseSpec);
            var vol = codes.ToDictionary(c => c, _ => 0.0); double worst = 0; int cells = 0;
            foreach (double s in stations)
            {
                var got = codes.ToDictionary(c => c, _ => 0.0);
                foreach (CalculatedShape sh in bl.GetAppliedAssemblyAtStation(s).Shapes)
                    foreach (string c in sh.CorridorCodes) { if (got.ContainsKey(c)) got[c] += sh.Area; else Check("mã lạ " + c, false); }
                var want = codes.ToDictionary(c => c, _ => 0.0);
                foreach (double f in new[] { 1.0, -1.0 })
                {
                    var spec = baseSpec.Clone(); spec.WNew = 6;
                    var eg = new Pwl(Section(s).Select(q => new Pt(f * q.o, q.z - Z)).Where(p => p.X >= 0).OrderBy(p => p.X));
                    SectionResult r;
                    if (spec.Bim)
                    {
                        var xs = spec.Layout.Widths(); if (ranh1 != null) xs[0] = ranh1;
                        r = SectionBuilder.BuildBim(spec, spec.Layout.Resolve(xs, spec.WNew, null), eg);
                    }
                    else r = SectionBuilder.Build(spec, eg);
                    foreach (var c in codes) want[c] += r.Area(c);
                }
                foreach (var c in codes)
                {
                    double d = Math.Abs(got[c] - want[c]); worst = Math.Max(worst, d); cells++;
                    Check($"[{title}] Km {s} {c}", d < 1e-3, d < 1e-3 ? "" : $"corridor {got[c]:0.0000} / tính {want[c]:0.0000}");
                    vol[c] += got[c];
                }
            }
            Log($"[{title}] {stations.Count} cọc, {cells} phép so, lệch lớn nhất {worst:0.0e+0} m2; tổng diện tích: " + string.Join(", ", vol.Select(v => $"{v.Key}={v.Value:0.00}")));
            if (!baseSpec.Bim) Check("có đủ mọi loại vật liệu", vol.Values.All(v => v > 0), string.Join(", ", vol.Where(v => v.Value <= 0).Select(v => v.Key)));
            Check("đủ cọc", stations.Count == 21, $"{stations.Count}");
            tr.Commit();
        }
    }
}
