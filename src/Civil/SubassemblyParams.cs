using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.DatabaseServices;
using BuVenhMoRong.Core;

namespace BuVenhMoRong.Civil
{
    /// <summary>Đọc / ghi thông số SectionSpec trên các subassembly BuVenhMoRong trong bản vẽ.</summary>
    public static class SubassemblyParams
    {
        public static bool IsOurs(Subassembly sub)
        {
            try
            {
                string cls = sub.GeometryGenerator.MacroOrClassName ?? "";
                if (cls.EndsWith(nameof(LevelingWideningSubassembly), StringComparison.Ordinal)) return true;
            }
            catch (System.Exception) { }
            // dự phòng: nhận theo tham số riêng của subassembly này
            try { _ = sub.ParamsDouble["DefaultOldWidth"].Value; _ = sub.ParamsLong["Side"].Value; return true; }
            catch (System.Exception) { return false; }
        }

        /// <summary>Các subassembly BuVenhMoRong trong đối tượng đã chọn (Assembly hoặc một Subassembly).</summary>
        public static List<ObjectId> Collect(Transaction tr, ObjectId picked)
        {
            var ids = new List<ObjectId>();
            var obj = tr.GetObject(picked, OpenMode.ForRead);
            if (obj is Subassembly one) { if (IsOurs(one)) ids.Add(picked); return ids; }
            if (obj is Assembly asm)
                foreach (AssemblyGroup g in asm.Groups)
                    foreach (ObjectId id in g.GetSubassemblyIds())
                        if (tr.GetObject(id, OpenMode.ForRead) is Subassembly s && IsOurs(s)) ids.Add(id);
            return ids;
        }

        public static int Side(Subassembly sub)
        {
            try { return sub.ParamsLong["Side"].Value; } catch (System.Exception) { return 0; }
        }

        /// <summary>Thông số hiện tại; tham số không có trên subassembly (bản cũ) lấy mặc định.</summary>
        public static SectionSpec Read(Subassembly sub)
        {
            var s = new SectionSpec();
            foreach (var p in ParamCatalog.All)
            {
                try
                {
                    p.Set(s, p.IsLong ? sub.ParamsLong[p.Name].Value : sub.ParamsDouble[p.Name].Value);
                }
                catch (System.Exception) { }
            }
            // thiếu tham số (bản cũ) hoặc JSON hỏng: hiện bảng mặc định để sửa lại
            try { s.Levels = LevelingTable.FromJson(sub.ParamsString[ParamCatalog.LevelsParam].Value); }
            catch (System.Exception) { s.Levels = LevelingTable.Default(); }
            return s;
        }

        /// <summary>Ghi thông số; trả về tên các tham số subassembly không có (chèn bằng bản cũ).</summary>
        public static List<string> Write(Subassembly sub, SectionSpec s)
        {
            var missing = new List<string>();
            foreach (var p in ParamCatalog.All)
            {
                try
                {
                    if (p.IsLong) sub.ParamsLong[p.Name].Value = (int)p.Get(s);
                    else sub.ParamsDouble[p.Name].Value = p.Get(s);
                }
                catch (System.Exception)
                {
                    // subassembly chèn bằng bản cũ (chưa có tham số Chạy BIM...): thêm tham số
                    try
                    {
                        if (p.IsLong) { var l = sub.ParamsLong.Add(p.Name, (int)p.Get(s)); l.DisplayName = p.Display; l.Description = p.Description; }
                        else
                        {
                            var d = sub.ParamsDouble.Add(p.Name, p.Get(s)); d.DisplayName = p.Display; d.Description = p.Description;
                            d.TypeInfo = (Autodesk.Civil.Runtime.TypeInfoDouble)(p.Kind switch { ParamKind.Grade => 9, ParamKind.SlopeRatio => 0, _ => 16 });
                        }
                    }
                    catch (System.Exception) { missing.Add(p.Name); }
                }
            }
            string json = (s.Levels ?? LevelingTable.Default()).ToJson();
            try { sub.ParamsString[ParamCatalog.LevelsParam].Value = json; }
            catch (System.Exception)
            {
                // subassembly chèn bằng bản cũ: thêm tham số bảng cấp
                try { sub.ParamsString.Add(ParamCatalog.LevelsParam, json).DisplayName = "Bảng cấp bù vênh"; }
                catch (System.Exception) { missing.Add(ParamCatalog.LevelsParam); }
            }
            return missing;
        }
    }
}
