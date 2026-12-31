using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace BuVenhMoRong.Core
{
    /// <summary>Sinh file .atc / .pkt / catalog Tool Palette từ ParamCatalog.</summary>
    public static class AtcWriter
    {
        public const string ToolId = "{5E0D7E0C-2B0A-4C5B-9F43-7A1C6B2D9E11}";
        public const string PaletteId = "{B1F3C7A2-6D54-4E0E-8C39-0F2E5D8A7B64}";
        public const string CatalogId = "{E7A4D91B-38C6-4F17-A5D2-91C0B6F3E820}";
        // Id của stock tool "Subassembly" trong Civil 3D (giống mọi .atc gốc của Autodesk)
        private const string StockSubassemblyTool = "{7F55AAC0-0256-48D7-BFA5-914702663FDE}";
        public const string ClassName = "BuVenhMoRong.Civil.LevelingWideningSubassembly";
        public const string ToolName = "Bù vênh + Cạp mở rộng";
        private const string Desc = "Tự chọn cấp kết cấu bù vênh theo chiều dày trên đường cũ (hoặc Chạy BIM: theo ranh cấp đã duyệt) và dựng kết cấu cạp mở rộng, đánh cấp; lề + taluy tùy chọn.";

        public const string CategoryId = "{3C8B5E21-9A47-4D06-B2F1-6E0A7C94D358}";

        /// <param name="dll">Tên DLL (trong .pkt) hoặc đường dẫn tuyệt đối (palette cài trên máy).</param>
        public static XDocument Palette(string dll, string image = null) => new(new XElement("Palette",
            new XAttribute("FileRevision", "20.1.0"), new XAttribute("Revision", "20.1.1"), new XAttribute("option", "0"),
            new XElement("ItemID", new XAttribute("idValue", PaletteId)),
            new XElement("Properties", new XElement("ItemName", "Bù vênh - Mở rộng"),
                new XElement("Images", new XAttribute("option", "0")), Time()),
            new XElement("CustomData", new XElement("Translation", new XAttribute("status", "1"))),
            new XElement("Tools", Tool(dll, image))));

        /// <summary>
        /// Catalog dạng Category như các catalog gốc của Civil 3D (Tool nằm ngay trong Tools): dùng cho
        /// SubassemblyCollection.ImportSubassembly, vốn chỉ tìm Tool theo ItemID trong catalog / category.
        /// </summary>
        public static XDocument Category(string dll) => new(new XElement("Category",
            new XElement("ItemID", new XAttribute("idValue", CategoryId)),
            new XElement("Properties", new XElement("ItemName", "BuVenhMoRong"),
                new XElement("Images", new XAttribute("option", "0")), Time()),
            new XElement("CustomData"), new XElement("Source"), new XElement("Palettes"), new XElement("Packages"),
            new XElement("Tools", Tool(dll, null))));

        private static XElement Tool(string dll, string image)
        {
            var ps = new XElement("Params",
                new XElement("Version", new XAttribute("DataType", "String"),
                    new XAttribute("DisplayName", "Phiên bản"), new XAttribute("Description", "Phiên bản subassembly"), "R2025"),
                Enum("Side", "Phía", "Phía dựng mặt cắt so với tim", 0, ("Right", "Phải", 0), ("Left", "Trái", 1)));
            var def = new SectionSpec();
            foreach (var p in ParamCatalog.All)
            {
                if (p.Kind == ParamKind.YesNo)
                {
                    ps.Add(Enum(p.Name, p.Display, p.Description, (int)p.Get(def), ("No", "Không", 0), ("Yes", "Có", 1)));
                    continue;
                }
                if (p.Kind == ParamKind.Integer)
                {
                    ps.Add(new XElement(p.Name, new XAttribute("DataType", "Long"),
                        new XAttribute("DisplayName", p.Display), new XAttribute("Description", p.Description), ((int)p.Get(def)).ToString()));
                    continue;
                }
                int type = p.Kind switch { ParamKind.Grade => 9, ParamKind.SlopeRatio => 0, _ => 16 };
                ps.Add(new XElement(p.Name, new XAttribute("DataType", "Double"), new XAttribute("TypeInfo", type),
                    new XAttribute("DisplayName", p.Display), new XAttribute("Description", p.Description),
                    p.Get(def).ToString("0.######", CultureInfo.InvariantCulture)));
            }
            ps.Add(new XElement(ParamCatalog.LevelsParam, new XAttribute("DataType", "String"),
                new XAttribute("DisplayName", "Bảng cấp bù vênh"),
                new XAttribute("Description", "Danh sách cấp bù vênh (JSON); sửa bằng lệnh BVM_CAUHINH"),
                def.Levels.ToJson()));

            XElement Images() => image == null
                ? new XElement("Images", new XAttribute("option", "0"))
                : new XElement("Images", new XAttribute("option", "0"),
                    new XElement("Image", new XAttribute("cx", 64), new XAttribute("cy", 64), new XAttribute("src", image)));

            return new XElement("Tool", new XAttribute("Revision", "20.1.1"), new XAttribute("option", "0"),
                    new XElement("ItemID", new XAttribute("idValue", ToolId)),
                    new XElement("Properties", new XElement("ItemName", ToolName), Images(),
                        new XElement("Description", Desc), new XElement("ToolTip", Desc), Time()),
                    new XElement("CustomData"), new XElement("Source"), new XElement("ToolType", "1"),
                    new XElement("StockToolRef", new XAttribute("idValue", StockSubassemblyTool)),
                    new XElement("Data",
                        new XElement("AeccDbSubassembly",
                            new XElement("GeometryGenerateMode", "UseDotNet"),
                            new XElement("DotNetClass", new XAttribute("Assembly", dll), ClassName),
                            ps),
                        new XElement("Units", "m")));
        }

        private static XElement Enum(string name, string disp, string desc, int def, params (string Key, string Disp, int V)[] items)
        {
            var e = new XElement(name, new XAttribute("DataType", "Long"),
                new XAttribute("DisplayName", disp), new XAttribute("Description", desc), def.ToString());
            var en = new XElement("Enum");
            foreach (var (k, d, v) in items) en.Add(new XElement(k, new XAttribute("DisplayName", d), v.ToString()));
            e.Add(en);
            return e;
        }

        private static XElement Time() => new("Time",
            new XAttribute("createdUniversalDateTime", "2026-01-01T00:00:00"),
            new XAttribute("modifiedUniversalDateTime", "2026-01-01T00:00:00"));

        public static void Save(XDocument d, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            // Không thụt dòng: Civil 3D đọc giá trị tham số kèm cả khoảng trắng.
            using var w = XmlWriter.Create(path, new XmlWriterSettings
            { Encoding = new UTF8Encoding(false), Indent = false, OmitXmlDeclaration = true });
            d.Save(w);
        }

        /// <summary>Thư mục Tool Palette hoàn chỉnh để thêm vào Tool Palettes File Locations.</summary>
        public static void WritePaletteFolder(string folder, string dllFullPath, string iconPath)
        {
            string image = null;
            if (iconPath != null && File.Exists(iconPath))
            {
                Directory.CreateDirectory(Path.Combine(folder, "Palettes", "Images"));
                File.Copy(iconPath, Path.Combine(folder, "Palettes", "Images", "BuVenhMoRong.png"), true);
                image = @".\Images\BuVenhMoRong.png";
            }
            Save(Palette(dllFullPath, image), Path.Combine(folder, "Palettes", "BuVenhMoRong.atc"));
            Save(new XDocument(new XElement("Catalog",
                new XAttribute("FileRevision", "25.0.0"), new XAttribute("Revision", "25.0.0"), new XAttribute("option", "0"),
                new XElement("ItemID", new XAttribute("idValue", CatalogId)),
                new XElement("Properties", new XElement("ItemName", "BuVenhMoRong"),
                    new XElement("Images", new XAttribute("option", "0")), Time()),
                new XElement("CustomData", new XElement("Translation", new XAttribute("status", "1"))),
                new XElement("Source"), new XElement("Tools"),
                new XElement("Palettes", new XElement("Palette", new XAttribute("Revision", "25.0.0"), new XAttribute("option", "0"),
                    new XElement("ItemID", new XAttribute("idValue", PaletteId)),
                    new XElement("Url", new XAttribute("href", @"Palettes\BuVenhMoRong.atc")),
                    new XElement("Properties", new XElement("ItemName", "Bù vênh - Mở rộng"),
                        new XElement("Images", new XAttribute("option", "0"))),
                    new XElement("Source"))),
                new XElement("Packages"), new XElement("Categories"), new XElement("StockTools"), new XElement("Catalogs"))),
                Path.Combine(folder, "AcTpCatalog.atc"));
        }

        /// <summary>.pkt = zip gồm .atc, .dll và ảnh, để nhập bằng Import Subassemblies của Civil 3D.</summary>
        public static void WritePkt(string pkt, string dllPath, string iconPath)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "bvm_" + Guid.NewGuid().ToString("N") + ".atc");
            bool icon = iconPath != null && File.Exists(iconPath);
            Save(Palette(Path.GetFileName(dllPath), icon ? @".\Images\BuVenhMoRong.png" : null), tmp);
            if (File.Exists(pkt)) File.Delete(pkt);
            using (var z = ZipFile.Open(pkt, ZipArchiveMode.Create))
            {
                z.CreateEntryFromFile(tmp, "BuVenhMoRong.atc");
                z.CreateEntryFromFile(dllPath, Path.GetFileName(dllPath));
                if (icon) z.CreateEntryFromFile(iconPath, "Images/BuVenhMoRong.png");
            }
            File.Delete(tmp);
        }
    }
}
