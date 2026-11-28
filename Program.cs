using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

namespace QuranFees
{
    // ===================== النماذج =====================
    public class Payment
    {
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
    }

    public class Family
    {
        public int Id { get; set; }
        public string Father { get; set; } = "";
        public string Phone { get; set; } = "";
        public int Children { get; set; }
        public decimal Fixed { get; set; }
        public decimal Discount { get; set; }
        public DateTime RegDate { get; set; }
        public List<Payment> Payments { get; set; } = new List<Payment>();

        [XmlIgnore] public decimal Due { get { return Math.Max(0, Fixed - Discount); } }
        [XmlIgnore] public decimal Paid { get { return Payments.Sum(p => p.Amount); } }
        [XmlIgnore] public decimal Remaining { get { return Due - Paid; } }
        [XmlIgnore]
        public DateTime? LastPay
        {
            get
            {
                if (Payments.Count == 0) return null;
                return Payments.Max(p => p.Date);
            }
        }
    }

    [XmlRoot("QuranFees")]
    public class Db
    {
        public decimal DefaultFixed { get; set; } = 1500;
        public int LateDays { get; set; } = 30;
        public List<Family> Families { get; set; } = new List<Family>();
    }

    // ===================== التخزين =====================
    static class Store
    {
        public static readonly string Dir = Path.GetDirectoryName(Application.ExecutablePath);
        public static readonly string DataPath = Path.Combine(Dir, "QuranFees_data.xml");
        static readonly string BackupDir = Path.Combine(Dir, "Backups");

        public static Db Load()
        {
            if (!File.Exists(DataPath)) return new Db();
            try { return ReadFile(DataPath); }
            catch
            {
                try { File.Move(DataPath, DataPath + ".broken_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")); } catch { }
                return new Db();
            }
        }

        public static Db ReadFile(string path)
        {
            var ser = new XmlSerializer(typeof(Db));
            using (var fs = File.OpenRead(path))
            {
                var d = (Db)ser.Deserialize(fs);
                if (d.Families == null) d.Families = new List<Family>();
                return d;
            }
        }

        public static void Save(Db db)
        {
            string tmp = DataPath + ".tmp";
            var ser = new XmlSerializer(typeof(Db));
            var st = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(true) };
            using (var w = XmlWriter.Create(tmp, st)) ser.Serialize(w, db);
            File.Copy(tmp, DataPath, true);
            File.Delete(tmp);
        }

        // نسخة تلقائية مرة في اليوم داخل مجلد Backups (آخر 30 نسخة)
        public static void AutoBackup()
        {
            try
            {
                if (!File.Exists(DataPath)) return;
                Directory.CreateDirectory(BackupDir);
                string p = Path.Combine(BackupDir, "auto_" + DateTime.Today.ToString("yyyy-MM-dd") + ".xml");
                if (!File.Exists(p)) File.Copy(DataPath, p);
                foreach (var old in new DirectoryInfo(BackupDir).GetFiles("auto_*.xml").OrderByDescending(x => x.Name).Skip(30))
                    old.Delete();
            }
            catch { }
        }

        public static void SnapshotBefore(string tag)
        {
            try
            {
                if (!File.Exists(DataPath)) return;
                Directory.CreateDirectory(BackupDir);
                File.Copy(DataPath, Path.Combine(BackupDir, tag + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xml"), true);
            }
            catch { }
        }
    }

    // ===================== أدوات =====================
    static class Util
    {
        // تحويل الأرقام العربية إلى لاتينية
        public static string Norm(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch >= '\u0660' && ch <= '\u0669') sb.Append((char)('0' + (ch - '\u0660')));
                else if (ch >= '\u06F0' && ch <= '\u06F9') sb.Append((char)('0' + (ch - '\u06F0')));
                else if (ch == '\u066B') sb.Append('.');
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static decimal ParseMoney(string s)
        {
            s = Norm(s).Replace(" ", "").Trim();
            decimal v;
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out v) && v > 0) return v;
            return 0;
        }

        public static string D(DateTime d) { return d.ToString("yyyy-MM-dd"); }
        public static string M(decimal v) { return v.ToString("0"); }
    }

    // ===================== واجهة =====================
    static class UI
    {
        public static readonly Color Green = Color.FromArgb(22, 101, 52);
        public static readonly Color Red = Color.FromArgb(178, 34, 34);
        public static readonly Color Bg = Color.FromArgb(232, 245, 233);
        public static readonly Font F = new Font("Tahoma", 10.5f);
        public static readonly Font FB = new Font("Tahoma", 11f, FontStyle.Bold);

        public static Button Btn(string text, EventHandler h, int w, Color? c = null)
        {
            var b = new Button
            {
                Text = text,
                Width = w,
                Height = 34,
                Font = F,
                BackColor = c ?? Green,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                RightToLeft = RightToLeft.Yes,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            if (h != null) b.Click += h;
            return b;
        }

        public static Label Cap(string text)
        {
            var l = new Label
            {
                Text = text,
                AutoSize = false,
                RightToLeft = RightToLeft.Yes,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = F,
                Height = 26,
                BackColor = Color.Transparent
            };
            l.Width = TextRenderer.MeasureText(text, F).Width + 8;
            return l;
        }

        public static Label Val(Color c, int w)
        {
            return new Label
            {
                AutoSize = false,
                Width = w,
                Height = 26,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = FB,
                ForeColor = c,
                RightToLeft = RightToLeft.Yes,
                Text = "0 دج",
                BackColor = Color.Transparent
            };
        }

        public static TextBox Txt(int w)
        {
            return new TextBox { Width = w, Font = F, RightToLeft = RightToLeft.Yes };
        }

        public static NumericUpDown Num(int w, decimal min, decimal max, decimal val, decimal step)
        {
            return new NumericUpDown
            {
                Width = w,
                Font = F,
                Minimum = min,
                Maximum = max,
                Value = Math.Min(Math.Max(val, min), max),
                Increment = step,
                TextAlign = HorizontalAlignment.Center,
                RightToLeft = RightToLeft.Yes
            };
        }

        public static DateTimePicker Date(int w)
        {
            return new DateTimePicker
            {
                Width = w,
                Font = F,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "yyyy-MM-dd",
                Value = DateTime.Today,
                RightToLeft = RightToLeft.Yes
            };
        }

        public static DataGridView Grid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                RightToLeft = RightToLeft.Yes,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 34,
                Font = F
            };
            g.RowTemplate.Height = 28;
            g.ColumnHeadersDefaultCellStyle.BackColor = Green;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Green;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = FB;
            g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            g.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(46, 125, 50);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            return g;
        }
    }

    // صف أدوات يرتب العناصر من اليمين إلى اليسار
    class RtlRow : Panel
    {
        readonly List<Control> items = new List<Control>();

        public RtlRow(int height)
        {
            Dock = DockStyle.Top;
            Height = height;
            Resize += (s, e) => Relayout();
        }

        public void Add(params Control[] cs)
        {
            foreach (var c in cs)
            {
                items.Add(c);
                Controls.Add(c);
            }
            Relayout();
        }

        void Relayout()
        {
            int x = ClientSize.Width - 12;
            foreach (var c in items)
            {
                c.Left = x - c.Width;
                c.Top = (Height - c.Height) / 2;
                x = c.Left - 8;
            }
        }
    }

    // ===================== الطباعة =====================
    static class Printer
    {
        static void Preview(IWin32Window owner, PrintDocument doc)
        {
            using (var dlg = new PrintPreviewDialog())
            {
                dlg.Document = doc;
                dlg.WindowState = FormWindowState.Maximized;
                dlg.UseAntiAlias = true;
                dlg.ShowIcon = false;
                dlg.ShowDialog(owner);
            }
        }

        public static void Table(IWin32Window owner, string title, string[] headers, double[] widths,
                                 List<string[]> rows, string[] footer)
        {
            int idx = 0;
            var doc = new PrintDocument();
            doc.DefaultPageSettings.Margins = new Margins(40, 40, 50, 50);
            doc.BeginPrint += (s, e) => { idx = 0; };
            doc.PrintPage += (s, e) =>
            {
                Graphics g = e.Graphics;
                Rectangle m = e.MarginBounds;
                using (var fTitle = new Font("Tahoma", 16, FontStyle.Bold))
                using (var fH = new Font("Tahoma", 10, FontStyle.Bold))
                using (var fB = new Font("Tahoma", 10))
                using (var fmt = new StringFormat(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap))
                using (var green = new SolidBrush(UI.Green))
                using (var gray = new SolidBrush(Color.FromArgb(238, 238, 238)))
                {
                    fmt.Alignment = StringAlignment.Center;
                    fmt.LineAlignment = StringAlignment.Center;
                    fmt.Trimming = StringTrimming.EllipsisCharacter;

                    float y = m.Top;
                    float rowH = 26;
                    g.DrawString(title, fTitle, Brushes.Black, new RectangleF(m.Left, y, m.Width, 36), fmt);
                    y += 46;

                    Action<string[], Font, Brush, Brush> drawRow = (cells, font, fg, bg) =>
                    {
                        float xr = m.Right;
                        for (int i = 0; i < cells.Length && i < widths.Length; i++)
                        {
                            float w = (float)(widths[i] * m.Width);
                            var r = new RectangleF(xr - w, y, w, rowH);
                            xr -= w;
                            if (bg != null) g.FillRectangle(bg, r);
                            g.DrawRectangle(Pens.Gray, r.X, r.Y, r.Width, r.Height);
                            g.DrawString(cells[i] ?? "", font, fg, new RectangleF(r.X + 2, r.Y, r.Width - 4, r.Height), fmt);
                        }
                        y += rowH;
                    };

                    drawRow(headers, fH, Brushes.White, green);
                    while (idx < rows.Count && y + rowH * 2 <= m.Bottom)
                    {
                        drawRow(rows[idx], fB, Brushes.Black, (idx % 2 == 1) ? gray : null);
                        idx++;
                    }
                    if (idx >= rows.Count && footer != null)
                        drawRow(footer, fH, Brushes.Black, gray);
                    e.HasMorePages = idx < rows.Count;
                }
            };
            Preview(owner, doc);
        }

        public static void Receipt(IWin32Window owner, Family f, Payment p)
        {
            var doc = new PrintDocument();
            doc.PrintPage += (s, e) =>
            {
                Graphics g = e.Graphics;
                Rectangle m = e.MarginBounds;
                using (var big = new Font("Tahoma", 20, FontStyle.Bold))
                using (var mid = new Font("Tahoma", 15, FontStyle.Bold))
                using (var nf = new Font("Tahoma", 13))
                using (var nb = new Font("Tahoma", 13, FontStyle.Bold))
                using (var center = new StringFormat(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap))
                using (var right = new StringFormat(StringFormatFlags.DirectionRightToLeft))
                {
                    center.Alignment = StringAlignment.Center;
                    center.LineAlignment = StringAlignment.Center;
                    right.Alignment = StringAlignment.Near;
                    right.LineAlignment = StringAlignment.Center;

                    float top = m.Top;
                    float y = top + 10;
                    g.DrawString("المدرسة القرآنية", big, Brushes.Black, new RectangleF(m.Left, y, m.Width, 40), center);
                    y += 44;
                    g.DrawString("وصل دفع", mid, Brushes.Black, new RectangleF(m.Left, y, m.Width, 34), center);
                    y += 42;
                    g.DrawLine(Pens.Black, m.Left, y, m.Right, y);
                    y += 12;

                    Action<string, string, bool> line = (label, val, bold) =>
                    {
                        g.DrawString(label + ": " + val, bold ? nb : nf, Brushes.Black,
                            new RectangleF(m.Left + 10, y, m.Width - 20, 30), right);
                        y += 34;
                    };

                    line("رقم الملف", f.Id.ToString(), false);
                    line("اسم الأب", f.Father, false);
                    line("عدد الأولاد", f.Children.ToString(), false);
                    line("تاريخ الدفع", Util.D(p.Date), false);
                    line("المبلغ المدفوع", Util.M(p.Amount) + " دج", true);
                    line("المبلغ المستحق", Util.M(f.Due) + " دج", false);
                    line("مجموع ما دُفع", Util.M(f.Paid) + " دج", false);
                    line("المتبقي", Util.M(f.Remaining) + " دج", true);
                    y += 10;
                    g.DrawString("الإمضاء: ..............................", nf, Brushes.Black,
                        new RectangleF(m.Left + 10, y, m.Width - 20, 30), right);
                    y += 40;
                    g.DrawRectangle(Pens.Black, m.Left - 5, top, m.Width + 10, y - top);
                }
                e.HasMorePages = false;
            };
            Preview(owner, doc);
        }
    }

    // ===================== تصدير Word (docx) =====================
    static class Docx
    {
        static string Cell(string text, int w, bool header, bool bold)
        {
            string fill = header ? "<w:shd w:val='clear' w:color='auto' w:fill='166534'/>" : "";
            string color = header ? "<w:color w:val='FFFFFF'/>" : "";
            string b = (header || bold) ? "<w:b/><w:bCs/>" : "";
            return "<w:tc><w:tcPr><w:tcW w:w='" + w + "' w:type='dxa'/>" + fill + "</w:tcPr>" +
                   "<w:p><w:pPr><w:bidi/><w:jc w:val='center'/></w:pPr><w:r><w:rPr>" +
                   "<w:rFonts w:ascii='Tahoma' w:hAnsi='Tahoma' w:cs='Tahoma'/>" + b + color +
                   "<w:sz w:val='20'/><w:szCs w:val='20'/><w:rtl/></w:rPr>" +
                   "<w:t xml:space='preserve'>" + SecurityElement.Escape(text ?? "") + "</w:t></w:r></w:p></w:tc>";
        }

        static string Row(string[] cells, double[] widths, bool header, bool bold)
        {
            var sb = new StringBuilder("<w:tr>");
            for (int i = 0; i < cells.Length; i++)
                sb.Append(Cell(cells[i], (int)(widths[i] * 10000), header, bold));
            sb.Append("</w:tr>");
            return sb.ToString();
        }

        static string Para(string text, int size, bool bold)
        {
            return "<w:p><w:pPr><w:bidi/><w:jc w:val='center'/></w:pPr><w:r><w:rPr>" +
                   "<w:rFonts w:ascii='Tahoma' w:hAnsi='Tahoma' w:cs='Tahoma'/>" + (bold ? "<w:b/><w:bCs/>" : "") +
                   "<w:sz w:val='" + size + "'/><w:szCs w:val='" + size + "'/><w:rtl/></w:rPr>" +
                   "<w:t xml:space='preserve'>" + SecurityElement.Escape(text) + "</w:t></w:r></w:p>";
        }

        public static void Save(string path, string title, string subtitle, string[] headers, double[] widths,
                                List<string[]> rows, string[] footer)
        {
            var body = new StringBuilder();
            body.Append(Para(title, 32, true));
            body.Append(Para(subtitle, 20, false));
            body.Append("<w:tbl><w:tblPr><w:bidiVisual/><w:tblW w:w='10000' w:type='dxa'/>" +
                        "<w:tblBorders>" +
                        "<w:top w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "<w:left w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "<w:bottom w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "<w:right w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "<w:insideH w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "<w:insideV w:val='single' w:sz='4' w:space='0' w:color='888888'/>" +
                        "</w:tblBorders></w:tblPr><w:tblGrid>");
            foreach (double w in widths) body.Append("<w:gridCol w:w='" + (int)(w * 10000) + "'/>");
            body.Append("</w:tblGrid>");
            body.Append(Row(headers, widths, true, false));
            foreach (var r in rows) body.Append(Row(r, widths, false, false));
            if (footer != null) body.Append(Row(footer, widths, false, true));
            body.Append("</w:tbl><w:p/>");

            string doc = "<?xml version='1.0' encoding='UTF-8' standalone='yes'?>" +
                         "<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body>" +
                         body +
                         "<w:sectPr><w:pgSz w:w='11906' w:h='16838'/>" +
                         "<w:pgMar w:top='1000' w:right='900' w:bottom='1000' w:left='900' w:header='500' w:footer='500' w:gutter='0'/>" +
                         "<w:bidi/></w:sectPr></w:body></w:document>";

            string types = "<?xml version='1.0' encoding='UTF-8' standalone='yes'?>" +
                           "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>" +
                           "<Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>" +
                           "<Default Extension='xml' ContentType='application/xml'/>" +
                           "<Override PartName='/word/document.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'/>" +
                           "</Types>";

            string rels = "<?xml version='1.0' encoding='UTF-8' standalone='yes'?>" +
                          "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>" +
                          "<Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='word/document.xml'/>" +
                          "</Relationships>";

            using (var fs = new FileStream(path, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Action<string, string> put = (name, content) =>
                {
                    var entry = zip.CreateEntry(name);
                    using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false))) w.Write(content);
                };
                put("[Content_Types].xml", types);
                put("_rels/.rels", rels);
                put("word/document.xml", doc);
            }
        }
    }

    // ===================== النافذة الرئيسية =====================
    public class MainForm : Form
    {
        Db db;
        int selId = 0;
        bool loading = false, rebuilding = false;

        TextBox txtFather, txtPhone, txtPaid, txtSearch;
        NumericUpDown numChildren, numDiscount, numFixed, numLate;
        Label lblDue, lblPrev, lblRem, lblStatus;
        DateTimePicker dtReg, dtPay;
        CheckBox chkApply;
        ComboBox cmbView;
        DataGridView grid;

        static readonly string[] ListHeaders = { "الرقم", "اسم الأب", "الهاتف", "عدد الأولاد", "المستحق", "المدفوع", "المتبقي" };
        static readonly double[] ListWidths = { 0.07, 0.28, 0.17, 0.10, 0.12, 0.12, 0.14 };

        public MainForm()
        {
            Text = "برنامج حقوق المدرسة القرآنية";
            Font = UI.F;
            RightToLeft = RightToLeft.Yes;
            BackColor = UI.Bg;
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterScreen;

            Store.AutoBackup();
            db = Store.Load();
            BuildUi();
            RefreshGrid();
            ClearForm();
        }

        // ---------- بناء الواجهة ----------
        void BuildUi()
        {
            txtFather = UI.Txt(230);
            txtPhone = UI.Txt(140);
            txtPaid = UI.Txt(100);
            txtSearch = UI.Txt(200);
            numChildren = UI.Num(70, 0, 99, 1, 1);
            numDiscount = UI.Num(100, 0, 1000000, 0, 100);
            numFixed = UI.Num(100, 0, 1000000, db.DefaultFixed, 100);
            numLate = UI.Num(80, 0, 3650, db.LateDays, 1);
            dtReg = UI.Date(130);
            dtPay = UI.Date(130);
            lblDue = UI.Val(UI.Green, 110);
            lblPrev = UI.Val(UI.Green, 100);
            lblRem = UI.Val(UI.Red, 110);
            chkApply = new CheckBox { Text = "تطبيق المبلغ الحالي عند التعديل", AutoSize = false, Font = UI.F, RightToLeft = RightToLeft.Yes, BackColor = Color.Transparent };
            chkApply.Width = TextRenderer.MeasureText(chkApply.Text, UI.F).Width + 34;
            chkApply.Height = 26;
            cmbView = new ComboBox { Width = 150, Font = UI.F, DropDownStyle = ComboBoxStyle.DropDownList, RightToLeft = RightToLeft.Yes };
            cmbView.Items.AddRange(new object[] { "الكل", "غير المدفوعين", "المدفوعون كليًا", "المتأخرون" });
            cmbView.SelectedIndex = 0;

            grid = UI.Grid();
            AddCol("id", "الرقم", 55);
            AddCol("father", "اسم الأب", 200);
            AddCol("phone", "الهاتف", 110);
            AddCol("children", "عدد الأولاد", 80);
            AddCol("fixed", "المبلغ الثابت", 90);
            AddCol("due", "المبلغ", 80);
            AddCol("paid", "المدفوع", 80);
            AddCol("rem", "المتبقي", 80);
            AddCol("reg", "تاريخ", 100);
            AddCol("last", "تاريخ آخر", 100);
            AddCol("disc", "الخصم", 70);
            grid.Columns["reg"].DefaultCellStyle.Format = "yyyy-MM-dd";
            grid.Columns["last"].DefaultCellStyle.Format = "yyyy-MM-dd";
            grid.SelectionChanged += (s, e) =>
            {
                if (rebuilding || loading) return;
                if (grid.SelectedRows.Count == 0) return;
                object tag = grid.SelectedRows[0].Tag;
                if (tag is int)
                {
                    int id = (int)tag;
                    Family f = db.Families.FirstOrDefault(x => x.Id == id);
                    if (f != null) LoadFamily(f);
                }
            };

            lblStatus = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = UI.FB,
                ForeColor = UI.Green,
                RightToLeft = RightToLeft.Yes,
                BackColor = Color.FromArgb(214, 236, 216)
            };

            var row1 = new RtlRow(46);
            row1.Add(UI.Cap("اسم الأب"), txtFather, UI.Cap("الهاتف"), txtPhone,
                     UI.Cap("عدد الأولاد"), numChildren, UI.Cap("الخصم (دج)"), numDiscount);

            var row2 = new RtlRow(46);
            row2.Add(UI.Cap("المبلغ الثابت"), numFixed, UI.Cap("المبلغ المستحق"), lblDue,
                     UI.Cap("المدفوع سابقًا"), lblPrev, UI.Cap("المبلغ المدفوع"), txtPaid,
                     UI.Cap("تاريخ الدفع"), dtPay);

            var row3 = new RtlRow(50);
            row3.Add(UI.Cap("تاريخ التسجيل"), dtReg, UI.Cap("المتبقي"), lblRem,
                     UI.Btn("إضافة", (s, e) => AddFamily(), 110),
                     UI.Btn("تعديل", (s, e) => EditFamily(), 110),
                     UI.Btn("حذف", (s, e) => DeleteFamily(), 110, UI.Red),
                     UI.Btn("جديد", (s, e) => ClearForm(), 110),
                     UI.Btn("الدفعات", (s, e) => ShowPayments(), 110));

            var row4 = new RtlRow(50);
            row4.Add(UI.Btn("وصل دفع", (s, e) => PrintReceipt(), 130),
                     UI.Btn("نسخة احتياطية", (s, e) => BackupNow(), 140),
                     UI.Btn("طباعة غير المدفوعين", (s, e) => PrintList("قائمة غير المدفوعين", db.Families.Where(f => f.Remaining > 0).OrderBy(f => f.Id).ToList()), 170),
                     UI.Btn("طباعة القائمة كاملة", (s, e) => PrintList("القائمة الكاملة لحقوق المدرسة القرآنية", db.Families.OrderBy(f => f.Id).ToList()), 170),
                     UI.Btn("حفظ القائمة Word", (s, e) => ExportWord(), 160));

            var row5 = new RtlRow(50);
            row5.Add(UI.Cap("عرض"), cmbView, UI.Cap("بحث"), txtSearch, chkApply,
                     UI.Btn("استرجاع نسخة", (s, e) => RestoreBackup(), 140),
                     UI.Btn("تقرير شهري", (s, e) => MonthlyReport(), 130));

            var row6 = new RtlRow(40);
            row6.Add(UI.Cap("تأخر بعد (يوم)"), numLate);

            // الترتيب مهم: الجدول أولًا ثم الصفوف من الأسفل إلى الأعلى
            Controls.Add(grid);
            Controls.Add(lblStatus);
            Controls.Add(row6);
            Controls.Add(row5);
            Controls.Add(row4);
            Controls.Add(row3);
            Controls.Add(row2);
            Controls.Add(row1);

            numFixed.ValueChanged += (s, e) =>
            {
                if (loading) return;
                if (selId == 0) { db.DefaultFixed = numFixed.Value; Persist(); }
                UpdateLabels();
            };
            numDiscount.ValueChanged += (s, e) => UpdateLabels();
            txtPaid.TextChanged += (s, e) => UpdateLabels();
            chkApply.CheckedChanged += (s, e) => UpdateLabels();
            txtSearch.TextChanged += (s, e) => RefreshGrid();
            cmbView.SelectedIndexChanged += (s, e) => RefreshGrid();
            numLate.ValueChanged += (s, e) =>
            {
                if (loading) return;
                db.LateDays = (int)numLate.Value;
                Persist();
                RefreshGrid();
            };
        }

        void AddCol(string name, string header, float weight)
        {
            int i = grid.Columns.Add(name, header);
            grid.Columns[i].FillWeight = weight;
        }

        // ---------- رسائل ----------
        void Msg(string s)
        {
            MessageBox.Show(this, s, Text, MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }

        bool Ask(string s)
        {
            return MessageBox.Show(this, s, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) == DialogResult.Yes;
        }

        void Persist()
        {
            try { Store.Save(db); }
            catch (Exception ex) { Msg("تعذر حفظ البيانات: " + ex.Message); }
        }

        // ---------- المنطق ----------
        Family Current()
        {
            if (selId == 0) return null;
            return db.Families.FirstOrDefault(x => x.Id == selId);
        }

        bool IsLate(Family f)
        {
            if (f.Remaining <= 0) return false;
            DateTime from = f.LastPay ?? f.RegDate;
            return (DateTime.Today - from.Date).TotalDays > db.LateDays;
        }

        List<Family> Filtered()
        {
            string q = Util.Norm(txtSearch.Text).Trim();
            IEnumerable<Family> r = db.Families;
            if (q.Length > 0)
                r = r.Where(f => (f.Father ?? "").Contains(q) || (f.Phone ?? "").Contains(q) || f.Id.ToString() == q);
            switch (cmbView.SelectedIndex)
            {
                case 1: r = r.Where(f => f.Remaining > 0); break;
                case 2: r = r.Where(f => f.Remaining <= 0); break;
                case 3: r = r.Where(f => IsLate(f)); break;
            }
            return r.OrderBy(f => f.Id).ToList();
        }

        void RefreshGrid()
        {
            if (grid == null) return;
            rebuilding = true;
            try
            {
                DataGridViewColumn sc = grid.SortedColumn;
                SortOrder so = grid.SortOrder;
                grid.Rows.Clear();
                List<Family> list = Filtered();
                foreach (Family f in list)
                {
                    int i = grid.Rows.Add(f.Id, f.Father, f.Phone, f.Children, f.Fixed, f.Due, f.Paid, f.Remaining,
                                          f.RegDate, f.LastPay, f.Discount);
                    DataGridViewRow row = grid.Rows[i];
                    row.Tag = f.Id;
                    Color bg = Color.White;
                    if (f.Remaining <= 0) bg = Color.FromArgb(220, 245, 220);
                    else if (IsLate(f)) bg = Color.FromArgb(255, 214, 214);
                    else if (f.Paid > 0) bg = Color.FromArgb(255, 243, 205);
                    row.DefaultCellStyle.BackColor = bg;
                }
                if (sc != null && so != SortOrder.None)
                    grid.Sort(sc, so == SortOrder.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending);

                grid.ClearSelection();
                if (selId != 0)
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (row.Tag is int && (int)row.Tag == selId)
                        {
                            row.Selected = true;
                            grid.CurrentCell = row.Cells[1];
                            break;
                        }
                    }
                }

                decimal due = list.Sum(f => f.Due), paid = list.Sum(f => f.Paid), rem = list.Sum(f => f.Remaining);
                lblStatus.Text = "عدد الآباء: " + list.Count + "     |     المستحق: " + Util.M(due) +
                                 " دج     |     المدفوع: " + Util.M(paid) + " دج     |     المتبقي: " + Util.M(rem) + " دج";
            }
            finally { rebuilding = false; }
        }

        void LoadFamily(Family f)
        {
            loading = true;
            selId = f.Id;
            txtFather.Text = f.Father;
            txtPhone.Text = f.Phone;
            numChildren.Value = Math.Min(Math.Max(f.Children, numChildren.Minimum), numChildren.Maximum);
            numDiscount.Value = Math.Min(Math.Max(f.Discount, numDiscount.Minimum), numDiscount.Maximum);
            numFixed.Value = Math.Min(Math.Max(f.Fixed, numFixed.Minimum), numFixed.Maximum);
            dtReg.Value = f.RegDate < dtReg.MinDate ? DateTime.Today : f.RegDate;
            dtPay.Value = DateTime.Today;
            txtPaid.Text = "";
            loading = false;
            UpdateLabels();
        }

        void ClearForm()
        {
            loading = true;
            selId = 0;
            txtFather.Text = "";
            txtPhone.Text = "";
            numChildren.Value = 1;
            numDiscount.Value = 0;
            numFixed.Value = Math.Min(Math.Max(db.DefaultFixed, numFixed.Minimum), numFixed.Maximum);
            dtReg.Value = DateTime.Today;
            dtPay.Value = DateTime.Today;
            txtPaid.Text = "";
            chkApply.Checked = false;
            rebuilding = true;
            grid.ClearSelection();
            rebuilding = false;
            loading = false;
            UpdateLabels();
            txtFather.Focus();
        }

        void UpdateLabels()
        {
            if (loading) return;
            Family f = Current();
            decimal fx = (f != null && !chkApply.Checked) ? f.Fixed : numFixed.Value;
            decimal due = Math.Max(0, fx - numDiscount.Value);
            decimal prev = f != null ? f.Paid : 0;
            decimal now = Util.ParseMoney(txtPaid.Text);
            decimal rem = due - prev - now;
            lblDue.Text = Util.M(due) + " دج";
            lblPrev.Text = Util.M(prev) + " دج";
            lblRem.Text = Util.M(rem) + " دج";
            lblRem.ForeColor = rem > 0 ? UI.Red : UI.Green;
        }

        // ---------- إضافة / تعديل / حذف ----------
        void AddFamily()
        {
            string name = txtFather.Text.Trim();
            if (name == "") { Msg("أدخل اسم الأب"); txtFather.Focus(); return; }
            if (db.Families.Any(x => x.Father == name) &&
                !Ask("يوجد أب مسجل بنفس الاسم. هل تريد إضافته مرة أخرى؟")) return;

            var f = new Family
            {
                Id = db.Families.Count == 0 ? 1 : db.Families.Max(x => x.Id) + 1,
                Father = name,
                Phone = Util.Norm(txtPhone.Text).Trim(),
                Children = (int)numChildren.Value,
                Fixed = numFixed.Value,
                Discount = numDiscount.Value,
                RegDate = dtReg.Value.Date
            };
            decimal amt = Util.ParseMoney(txtPaid.Text);
            if (amt > 0)
            {
                if (amt > f.Due && !Ask("المبلغ المدفوع أكبر من المبلغ المستحق. هل تريد المتابعة؟")) return;
                f.Payments.Add(new Payment { Date = dtPay.Value.Date, Amount = amt });
            }
            db.Families.Add(f);
            Persist();
            ClearForm();
            RefreshGrid();
        }

        void EditFamily()
        {
            Family f = Current();
            if (f == null) { Msg("اختر أبًا من القائمة أولًا"); return; }
            string name = txtFather.Text.Trim();
            if (name == "") { Msg("أدخل اسم الأب"); return; }

            decimal newFixed = chkApply.Checked ? numFixed.Value : f.Fixed;
            decimal due = Math.Max(0, newFixed - numDiscount.Value);
            decimal amt = Util.ParseMoney(txtPaid.Text);
            if (amt > 0 && amt > due - f.Paid &&
                !Ask("المبلغ المدفوع أكبر من المتبقي. هل تريد المتابعة؟")) return;

            f.Father = name;
            f.Phone = Util.Norm(txtPhone.Text).Trim();
            f.Children = (int)numChildren.Value;
            f.Discount = numDiscount.Value;
            f.RegDate = dtReg.Value.Date;
            f.Fixed = newFixed;
            if (amt > 0) f.Payments.Add(new Payment { Date = dtPay.Value.Date, Amount = amt });
            Persist();
            LoadFamily(f);
            RefreshGrid();
        }

        void DeleteFamily()
        {
            Family f = Current();
            if (f == null) { Msg("اختر أبًا من القائمة أولًا"); return; }
            if (!Ask("هل تريد حذف \"" + f.Father + "\" نهائيًا مع كل دفعاته؟")) return;
            db.Families.Remove(f);
            Persist();
            ClearForm();
            RefreshGrid();
        }

        // ---------- الدفعات ----------
        void ShowPayments()
        {
            Family f = Current();
            if (f == null) { Msg("اختر أبًا من القائمة أولًا"); return; }
            using (var dlg = new Form())
            {
                dlg.Text = "دفعات: " + f.Father;
                dlg.RightToLeft = RightToLeft.Yes;
                dlg.Font = UI.F;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(520, 420);
                dlg.BackColor = UI.Bg;

                DataGridView g = UI.Grid();
                g.Columns.Add("d", "التاريخ");
                g.Columns.Add("a", "المبلغ (دج)");
                g.Columns["d"].DefaultCellStyle.Format = "yyyy-MM-dd";
                var info = new Label
                {
                    Dock = DockStyle.Bottom,
                    Height = 36,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = UI.FB,
                    ForeColor = UI.Green,
                    RightToLeft = RightToLeft.Yes
                };

                Action fill = () =>
                {
                    g.Rows.Clear();
                    foreach (Payment p in f.Payments.OrderBy(x => x.Date))
                    {
                        int i = g.Rows.Add(p.Date, p.Amount);
                        g.Rows[i].Tag = p;
                    }
                    info.Text = "المدفوع: " + Util.M(f.Paid) + " دج   |   المستحق: " + Util.M(f.Due) +
                                " دج   |   المتبقي: " + Util.M(f.Remaining) + " دج";
                };

                var btnDel = UI.Btn("حذف الدفعة المحددة", (s, e) =>
                {
                    if (g.CurrentRow == null) return;
                    Payment p = g.CurrentRow.Tag as Payment;
                    if (p == null) return;
                    if (!Ask("حذف دفعة " + Util.M(p.Amount) + " دج بتاريخ " + Util.D(p.Date) + " ؟")) return;
                    f.Payments.Remove(p);
                    Persist();
                    fill();
                    RefreshGrid();
                    UpdateLabels();
                }, 180, UI.Red);
                var btnClose = UI.Btn("إغلاق", (s, e) => dlg.Close(), 100);

                var row = new RtlRow(50);
                row.Add(btnDel, btnClose);
                dlg.Controls.Add(g);
                dlg.Controls.Add(info);
                dlg.Controls.Add(row);
                fill();
                dlg.ShowDialog(this);
            }
        }

        void PrintReceipt()
        {
            Family f = Current();
            if (f == null) { Msg("اختر أبًا من القائمة أولًا"); return; }
            if (f.Payments.Count == 0) { Msg("لا توجد دفعات مسجلة لهذا الأب"); return; }
            Payment p = f.Payments.OrderBy(x => x.Date).Last();
            Printer.Receipt(this, f, p);
        }

        // ---------- القوائم والطباعة ----------
        class ListData
        {
            public List<string[]> Rows = new List<string[]>();
            public string[] Footer;
        }

        ListData BuildRows(List<Family> list)
        {
            var d = new ListData();
            foreach (Family f in list)
                d.Rows.Add(new[] { f.Id.ToString(), f.Father, f.Phone, f.Children.ToString(), Util.M(f.Due), Util.M(f.Paid), Util.M(f.Remaining) });
            d.Footer = new[] { "", "المجموع (" + list.Count + ")", "", list.Sum(f => f.Children).ToString(),
                               Util.M(list.Sum(f => f.Due)), Util.M(list.Sum(f => f.Paid)), Util.M(list.Sum(f => f.Remaining)) };
            return d;
        }

        void PrintList(string title, List<Family> list)
        {
            if (list.Count == 0) { Msg("لا توجد بيانات للطباعة"); return; }
            ListData d = BuildRows(list);
            Printer.Table(this, title + " - " + Util.D(DateTime.Today), ListHeaders, ListWidths, d.Rows, d.Footer);
        }

        void ExportWord()
        {
            List<Family> list = Filtered();
            if (list.Count == 0) { Msg("لا توجد بيانات للحفظ"); return; }
            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "مستند Word (*.docx)|*.docx";
                sfd.FileName = "قائمة_المدرسة_القرآنية_" + Util.D(DateTime.Today) + ".docx";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ListData d = BuildRows(list);
                    Docx.Save(sfd.FileName, "قائمة حقوق المدرسة القرآنية", "التاريخ: " + Util.D(DateTime.Today),
                              ListHeaders, ListWidths, d.Rows, d.Footer);
                    if (Ask("تم حفظ الملف. هل تريد فتحه الآن؟"))
                        Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
                catch (Exception ex) { Msg("تعذر حفظ الملف: " + ex.Message); }
            }
        }

        // ---------- التقرير الشهري ----------
        void MonthlyReport()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "التقرير الشهري";
                dlg.RightToLeft = RightToLeft.Yes;
                dlg.Font = UI.F;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(720, 520);
                dlg.BackColor = UI.Bg;

                var dtm = new DateTimePicker
                {
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "yyyy / MM",
                    ShowUpDown = true,
                    Width = 120,
                    Font = UI.F,
                    Value = DateTime.Today,
                    RightToLeft = RightToLeft.Yes
                };
                DataGridView g = UI.Grid();
                g.Columns.Add("d", "التاريخ");
                g.Columns.Add("n", "اسم الأب");
                g.Columns.Add("a", "المبلغ (دج)");
                g.Columns["d"].DefaultCellStyle.Format = "yyyy-MM-dd";
                var info = new Label
                {
                    Dock = DockStyle.Bottom,
                    Height = 64,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = UI.FB,
                    ForeColor = UI.Green,
                    RightToLeft = RightToLeft.Yes
                };
                var rows = new List<string[]>();
                decimal total = 0;

                Action fill = () =>
                {
                    int y = dtm.Value.Year, mo = dtm.Value.Month;
                    var pays = db.Families
                        .SelectMany(f => f.Payments.Select(p => new { F = f, P = p }))
                        .Where(x => x.P.Date.Year == y && x.P.Date.Month == mo)
                        .OrderBy(x => x.P.Date).ToList();
                    g.Rows.Clear();
                    rows.Clear();
                    foreach (var x in pays)
                    {
                        g.Rows.Add(x.P.Date, x.F.Father, x.P.Amount);
                        rows.Add(new[] { Util.D(x.P.Date), x.F.Father, Util.M(x.P.Amount) });
                    }
                    total = pays.Sum(x => x.P.Amount);
                    int newReg = db.Families.Count(f => f.RegDate.Year == y && f.RegDate.Month == mo);
                    info.Text = "عدد الدفعات: " + pays.Count + "   |   المجموع المحصّل: " + Util.M(total) +
                                " دج\nتسجيلات جديدة في هذا الشهر: " + newReg;
                };
                dtm.ValueChanged += (s, e) => fill();

                var btnPrint = UI.Btn("طباعة التقرير", (s, e) =>
                {
                    if (rows.Count == 0) { Msg("لا توجد دفعات في هذا الشهر"); return; }
                    Printer.Table(dlg, "التقرير الشهري - " + dtm.Value.ToString("yyyy-MM"),
                        new[] { "التاريخ", "اسم الأب", "المبلغ (دج)" }, new[] { 0.25, 0.50, 0.25 },
                        rows, new[] { "", "المجموع", Util.M(total) });
                }, 150);
                var btnClose = UI.Btn("إغلاق", (s, e) => dlg.Close(), 100);

                var row = new RtlRow(52);
                row.Add(UI.Cap("الشهر"), dtm, btnPrint, btnClose);
                dlg.Controls.Add(g);
                dlg.Controls.Add(info);
                dlg.Controls.Add(row);
                fill();
                dlg.ShowDialog(this);
            }
        }

        // ---------- النسخ الاحتياطي ----------
        void BackupNow()
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "نسخة احتياطية (*.xml)|*.xml";
                sfd.FileName = "نسخة_المدرسة_" + Util.D(DateTime.Today) + ".xml";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Store.Save(db);
                    File.Copy(Store.DataPath, sfd.FileName, true);
                    Msg("تم حفظ النسخة الاحتياطية بنجاح");
                }
                catch (Exception ex) { Msg("تعذر حفظ النسخة: " + ex.Message); }
            }
        }

        void RestoreBackup()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Filter = "نسخة احتياطية (*.xml)|*.xml";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                Db loaded;
                try { loaded = Store.ReadFile(ofd.FileName); }
                catch { Msg("هذا الملف ليس نسخة صالحة من البرنامج"); return; }
                if (!Ask("سيتم استبدال البيانات الحالية (" + db.Families.Count + " أب) بالنسخة (" + loaded.Families.Count +
                         " أب). تُحفظ نسخة من البيانات الحالية تلقائيًا قبل الاستبدال. هل تريد المتابعة؟")) return;
                Store.SnapshotBefore("before_restore");
                db = loaded;
                Persist();
                loading = true;
                numLate.Value = Math.Min(Math.Max(db.LateDays, numLate.Minimum), numLate.Maximum);
                loading = false;
                ClearForm();
                RefreshGrid();
                Msg("تم استرجاع النسخة بنجاح");
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            var ci = CultureInfo.InvariantCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = ci;
            CultureInfo.DefaultThreadCurrentCulture = ci;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
