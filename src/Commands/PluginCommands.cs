using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using BuVenhMoRong.Civil;
using BuVenhMoRong.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(BuVenhMoRong.Commands.PluginCommands))]

namespace BuVenhMoRong.Commands
{
    public class PluginCommands
    {
        private static string DllPath => System.Reflection.Assembly.GetExecutingAssembly().Location;
        private static string IconPath => Path.Combine(Path.GetDirectoryName(DllPath), "BuVenhMoRong.png");
        private static string PaletteFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BuVenhMoRong", "ToolPalette");

        /// <summary>Chèn trực tiếp subassembly vào bản vẽ, không cần Tool Palette.</summary>
        [CommandMethod("BVM_CHEN")]
        public void Insert()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var kw = new PromptKeywordOptions("\nPhía mặt cắt [Phai/Trai/Haiben]") { AllowNone = true };
            foreach (var k in new[] { "Phai", "Trai", "Haiben" }) kw.Keywords.Add(k);
            kw.Keywords.Default = "Haiben";
            var side = ed.GetKeywords(kw);
            if (side.Status != PromptStatus.OK) return;

            var eo = new PromptEntityOptions("\nChọn Assembly để gắn vào <Enter = đặt rời>: ") { AllowNone = true };
            eo.SetRejectMessage("\nPhải chọn Assembly.");
            eo.AddAllowedClass(typeof(Autodesk.Civil.DatabaseServices.Assembly), true);
            var asm = ed.GetEntity(eo);
            if (asm.Status != PromptStatus.OK && asm.Status != PromptStatus.None) return;

            var at = Autodesk.AutoCAD.Geometry.Point3d.Origin;
            if (asm.Status == PromptStatus.None)
            {
                var pt = ed.GetPoint("\nChọn điểm đặt: ");
                if (pt.Status != PromptStatus.OK) return;
                at = pt.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            }

            int n = 0;
            foreach (bool left in new[] { false, true })
            {
                if (left && side.StringResult == "Phai" || !left && side.StringResult == "Trai") continue;
                try
                {
                    SubassemblyImporter.Import(doc.Database, DllPath, left, at,
                        asm.Status == PromptStatus.OK ? asm.ObjectId : ObjectId.Null);
                }
                catch (System.Exception ex)
                {
                    if (n > 0) ed.WriteMessage($"\nĐã chèn {n} subassembly.");
                    ed.WriteMessage($"\nKhông chèn được subassembly {(left ? "trái" : "phải")}: {ex.Message}" +
                        "\nCó thể dùng Insert > Import Subassemblies với file BuVenhMoRong.pkt thay cho BVM_CHEN.");
                    return;
                }
                n++;
            }
            ed.WriteMessage($"\nĐã chèn {n} subassembly. Nhớ gán target EG_Surface khi tạo corridor.");
        }

        /// <summary>Sinh .atc và thêm thư mục palette vào Tool Palettes File Locations của profile hiện hành.</summary>
        [CommandMethod("BVM_PALETTE")]
        public void RegisterPalette()
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument.Editor;
            AtcWriter.WritePaletteFolder(PaletteFolder, DllPath, IconPath);
            dynamic files = ((dynamic)AcApp.Preferences).Files;
            string current = files.ToolPalettePath;
            bool have = current.Split(';').Any(p => string.Equals(p.Trim().TrimEnd('\\'), PaletteFolder, StringComparison.OrdinalIgnoreCase));
            if (!have) files.ToolPalettePath = current.TrimEnd(';') + ";" + PaletteFolder;
            ed.WriteMessage($"\nPalette 'Bù vênh - Mở rộng' đã ghi tại {PaletteFolder}." +
                "\nNếu chưa thấy tab này trong Tool Palettes (Ctrl+3), khởi động lại Civil 3D.");
        }

        /// <summary>Sửa thông số subassembly bằng cửa sổ có hình mặt cắt vẽ lại theo số nhập.</summary>
        [CommandMethod("BVM_CAUHINH")]
        public void Configure()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var eo = new PromptEntityOptions("\nChọn Assembly hoặc subassembly BuVenhMoRong: ");
            eo.SetRejectMessage("\nPhải chọn Assembly hoặc Subassembly.");
            eo.AddAllowedClass(typeof(Autodesk.Civil.DatabaseServices.Assembly), true);
            eo.AddAllowedClass(typeof(Subassembly), true);
            var pick = ed.GetEntity(eo);
            if (pick.Status != PromptStatus.OK) return;

            List<ObjectId> ids;
            SectionSpec spec;
            string target;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ids = SubassemblyParams.Collect(tr, pick.ObjectId);
                if (ids.Count == 0)
                {
                    ed.WriteMessage("\nKhông có subassembly BuVenhMoRong trong đối tượng đã chọn. Chèn bằng BVM_CHEN.");
                    return;
                }
                var subs = ids.Select(id => (Subassembly)tr.GetObject(id, OpenMode.ForRead)).ToList();
                // lấy thông số của bên phải trước (nếu có)
                var first = subs.OrderBy(s => SubassemblyParams.Side(s)).First();
                spec = SubassemblyParams.Read(first);
                target = ids.Count == 1
                    ? $"Sửa subassembly '{first.Name}'."
                    : $"Sửa {ids.Count} subassembly: {string.Join(", ", subs.Select(s => "'" + s.Name + "'"))}. Thông số đang hiện lấy từ '{first.Name}', khi lưu ghi cho tất cả.";
                tr.Commit();
            }

            var win = new UI.ParamWindow(spec, target);
            if (AcApp.ShowModalWindow(win) != true) return;

            var missing = new SortedSet<string>();
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                    missing.UnionWith(SubassemblyParams.Write((Subassembly)tr.GetObject(id, OpenMode.ForWrite), win.Result));
                tr.Commit();
            }
            ed.WriteMessage($"\nĐã ghi thông số cho {ids.Count} subassembly.");
            if (missing.Count > 0)
                ed.WriteMessage($"\nSubassembly chèn bằng bản cũ không có tham số: {string.Join(", ", missing)}. Xóa và chèn lại bằng BVM_CHEN để dùng đủ thông số.");
            if (win.RebuildRequested)
            {
                CivilApplication.ActiveDocument.CorridorCollection.RebuildAll();
                ed.WriteMessage("\nĐã rebuild các corridor.");
            }
            else ed.WriteMessage(" Rebuild corridor để áp dụng.");
        }
    }
}
