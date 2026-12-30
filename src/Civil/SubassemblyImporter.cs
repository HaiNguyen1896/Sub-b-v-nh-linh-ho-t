using System;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using BuVenhMoRong.Core;

namespace BuVenhMoRong.Civil
{
    public static class SubassemblyImporter
    {
        /// <summary>
        /// Thư mục catalog cố định. Không dùng thư mục tạm rồi xóa: Civil 3D nhớ catalog đã nạp theo ItemID,
        /// lần nhập thứ hai trỏ tới file khác cùng ID thì không tìm thấy subassembly.
        /// </summary>
        private static string CatalogDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BuVenhMoRong", "Catalog");

        /// <summary>Tạo subassembly từ .atc sinh sẵn và (nếu có) gắn vào assembly.</summary>
        public static ObjectId Import(Database db, string dllPath, bool left, Point3d at, ObjectId assemblyId)
        {
            // Catalog dạng Category như catalog gốc của Civil 3D
            string cat = Path.Combine(CatalogDir, "BuVenhMoRong.atc");
            Directory.CreateDirectory(CatalogDir);
            WriteIfChanged(AtcWriter.Category(dllPath), cat);

            var subs = CivilApplication.ActiveDocument.SubassemblyCollection;
            string stem = "BuVenhMoRong - " + (left ? "Trái" : "Phải"), name = stem;
            using var tr = db.TransactionManager.StartTransaction();
            for (int i = 2; Exists(subs, name); i++) name = $"{stem} ({i})";

            ObjectId id;
            Subassembly sub;
            try
            {
                id = subs.ImportSubassembly(name, cat, AtcWriter.ToolId, at);
                sub = (Subassembly)tr.GetObject(id, OpenMode.ForWrite);
            }
            catch (System.Exception e1)
            {
                // Civil 3D không nhận .atc: tạo từ subassembly gốc rồi thay bộ sinh hình + tham số
                try { (id, sub) = FromStock(tr, subs, name, dllPath, at); }
                catch (System.Exception e2)
                {
                    throw new InvalidOperationException($"{e1.Message} (catalog {cat}); cách 2: {e2.Message}", e1);
                }
            }
            if (left) sub.ParamsLong["Side"].Value = 1;
            if (!assemblyId.IsNull)
                ((Autodesk.Civil.DatabaseServices.Assembly)tr.GetObject(assemblyId, OpenMode.ForWrite)).AddSubassembly(id);
            tr.Commit();
            return id;
        }

        /// <summary>
        /// Tạo subassembly BasicLane gốc của Civil 3D, đổi bộ sinh hình sang lớp .NET của plugin,
        /// xóa tham số cũ rồi thêm đủ tham số theo ParamCatalog (tên hiển thị + mô tả như trong .atc).
        /// </summary>
        private static (ObjectId, Subassembly) FromStock(Transaction tr, SubassemblyCollection subs, string name, string dllPath, Point3d at)
        {
            var id = subs.ImportStockSubassembly(name, "Subassembly.BasicLane", at);
            var sub = (Subassembly)tr.GetObject(id, OpenMode.ForWrite);
            sub.GeometryGenerator = new SubassemblyGenerator(SubassemblyGeometryGenerateMode.UseDotNet, dllPath, AtcWriter.ClassName);
            sub.EraseAllParams();
            var side = sub.ParamsLong.Add("Side", 0);
            side.DisplayName = "Phía (0 = phải, 1 = trái)"; side.Description = "Phía dựng mặt cắt so với tim";
            var def = new SectionSpec();
            ushort order = 1;
            foreach (var p in ParamCatalog.All)
            {
                if (p.IsLong)
                {
                    var l = sub.ParamsLong.Add(p.Name, (int)p.Get(def));
                    l.DisplayName = p.Kind == ParamKind.YesNo ? p.Display + " (0 = không, 1 = có)" : p.Display; l.Description = p.Description; l.DisplayOrder = order++;
                    continue;
                }
                var d = sub.ParamsDouble.Add(p.Name, p.Get(def));
                d.DisplayName = p.Display; d.Description = p.Description; d.DisplayOrder = order++;
                // cùng mã kiểu như trong .atc: 16 = khoảng cách, 9 = dốc, 0 = số thường
                d.TypeInfo = (Autodesk.Civil.Runtime.TypeInfoDouble)(p.Kind switch { ParamKind.Grade => 9, ParamKind.SlopeRatio => 0, _ => 16 });
            }
            var lv = sub.ParamsString.Add(ParamCatalog.LevelsParam, def.Levels.ToJson());
            lv.DisplayName = "Bảng cấp bù vênh"; lv.Description = "Danh sách cấp bù vênh (JSON); sửa bằng lệnh BVM_CAUHINH";
            return (id, sub);
        }

        /// <summary>Chỉ ghi khi nội dung đổi (ví dụ cài bản mới), để file Civil 3D đã nạp giữ nguyên.</summary>
        private static void WriteIfChanged(System.Xml.Linq.XDocument doc, string path)
        {
            string tmp = path + ".new";
            AtcWriter.Save(doc, tmp);
            if (File.Exists(path) && File.ReadAllText(path) == File.ReadAllText(tmp)) { File.Delete(tmp); return; }
            File.Copy(tmp, path, true);
            File.Delete(tmp);
        }

        private static bool Exists(SubassemblyCollection subs, string name)
        {
            try { return subs.GetSubassemblyIdsByName(name).Count > 0; }
            catch (System.Exception) { return false; }
        }
    }
}
