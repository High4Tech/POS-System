using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualBasic.FileIO;

namespace SupermarketPos.Wpf.Common;

// Read values only. Formulas and external workbook links are never executed.
public static class ProductImportFile
{
    public static string[][] Read(string path)
    {
        if(new FileInfo(path).Length>20*1024*1024)throw new InvalidDataException("Import file exceeds 20 MB.");
        if(Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))
        {
            using var parser=new TextFieldParser(path){HasFieldsEnclosedInQuotes=true,TextFieldType=FieldType.Delimited};parser.SetDelimiters(",");
            var rows=new List<string[]>();while(!parser.EndOfData){if(rows.Count>=50001)throw new InvalidDataException("Import exceeds 50,000 rows.");rows.Add(parser.ReadFields()??[]);}return rows.ToArray();
        }
        if(!Path.GetExtension(path).Equals(".xlsx",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Use CSV or XLSX.");
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count>2000)throw new InvalidDataException("Too many workbook parts.");
        XDocument Xml(string name)
        {
            var entry=zip.GetEntry(name)??throw new InvalidDataException("Invalid workbook part.");
            if(entry.Length>16*1024*1024)throw new InvalidDataException("Workbook part exceeds 16 MB.");
            using var stream=entry.Open();using var reader=XmlReader.Create(stream,new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024});return XDocument.Load(reader);
        }
        var shared=zip.GetEntry("xl/sharedStrings.xml") is null?[]:Xml("xl/sharedStrings.xml").Descendants().Where(e=>e.Name.LocalName=="si").Select(e=>string.Concat(e.Descendants().Where(t=>t.Name.LocalName=="t").Select(t=>t.Value))).ToArray();
        var workbook=Xml("xl/workbook.xml");
        var date1904=workbook.Descendants().Any(e=>e.Name.LocalName=="workbookPr"&&(string?)e.Attribute("date1904") is "1" or "true");
        var dateStyles=new HashSet<int>();
        if(zip.GetEntry("xl/styles.xml") is not null)
        {
            var styles=Xml("xl/styles.xml");
            var custom=styles.Descendants().Where(e=>e.Name.LocalName=="numFmt").ToDictionary(e=>(string?)e.Attribute("numFmtId")??"",e=>(string?)e.Attribute("formatCode")??"");
            var formats=styles.Descendants().FirstOrDefault(e=>e.Name.LocalName=="cellXfs")?.Elements().ToArray()??[];
            for(var i=0;i<formats.Length;i++)
            {
                var number=(string?)formats[i].Attribute("numFmtId")??"";
                if(int.TryParse(number,out var builtin)&&builtin is >=14 and <=22 or >=45 and <=47 || custom.TryGetValue(number,out var code)&&System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace(code,"\"[^\"]*\"|\\\\.",""),"[yd]",System.Text.RegularExpressions.RegexOptions.IgnoreCase))dateStyles.Add(i);
            }
        }
        var sheet=workbook.Descendants().First(e=>e.Name.LocalName=="sheet");
        var id=sheet.Attributes().Single(a=>a.Name.LocalName=="id").Value;
        var link=Xml("xl/_rels/workbook.xml.rels").Descendants().Single(e=>e.Name.LocalName=="Relationship"&&(string?)e.Attribute("Id")==id);
        if((string?)link.Attribute("TargetMode")=="External")throw new InvalidDataException("External worksheets are unsupported.");
        var target=((string?)link.Attribute("Target")??"").Replace('\\','/');
        if(target.Contains(".."))throw new InvalidDataException("Invalid worksheet path.");
        target=target.StartsWith('/')?target.TrimStart('/') : "xl/"+target;
        var result=new List<string[]>();
        foreach(var row in Xml(target).Descendants().Where(e=>e.Name.LocalName=="row"))
        {
            if(result.Count>=50001)throw new InvalidDataException("Import exceeds 50,000 rows.");
            var cells=new Dictionary<int,string>();
            foreach(var cell in row.Elements().Where(e=>e.Name.LocalName=="c"))
            {
                var reference=(string?)cell.Attribute("r")??throw new InvalidDataException("Missing cell reference.");int column=0;
                foreach(var letter in reference.TakeWhile(char.IsAsciiLetterUpper))column=checked(column*26+letter-'A'+1);
                if(column is <1 or >256)throw new InvalidDataException("Import supports at most 256 columns.");
                if(cell.Elements().Any(e=>e.Name.LocalName=="f"))throw new InvalidDataException("Replace formulas with values before importing.");
                var value=cell.Elements().FirstOrDefault(e=>e.Name.LocalName=="v")?.Value??string.Concat(cell.Descendants().Where(e=>e.Name.LocalName=="t").Select(e=>e.Value));
                if((string?)cell.Attribute("t")=="s")value=int.TryParse(value,out var index)&&index>=0&&index<shared.Length?shared[index]:throw new InvalidDataException("Invalid shared string.");
                else if(int.TryParse((string?)cell.Attribute("s"),out var style)&&dateStyles.Contains(style)&&double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var days))
                    value=DateTime.FromOADate(days+(date1904?1462:0)).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                if(value.Length>65536)throw new InvalidDataException("Import cell exceeds 64 KB.");
                cells[column-1]=value;
            }
            if(cells.Count>0)result.Add(Enumerable.Range(0,cells.Keys.Max()+1).Select(i=>cells.GetValueOrDefault(i,"")).ToArray());
        }
        return result.ToArray();
    }
}
