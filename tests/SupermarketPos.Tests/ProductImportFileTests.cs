using System.IO.Compression;
using SupermarketPos.Wpf.Common;

namespace SupermarketPos.Tests;

public sealed class ProductImportFileTests
{
    [Fact]public void CsvPreservesQuotedCommasNewlinesAndLeadingZeroBarcodes()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".csv");
        try{File.WriteAllText(path,"Name,Barcode,Stock\r\n\"Drug, 500mg\",0012345,2\r\n\"First\nSecond\",A,0");var rows=ProductImportFile.Read(path);Assert.Equal(3,rows.Length);Assert.Equal("Drug, 500mg",rows[1][0]);Assert.Equal("0012345",rows[1][1]);Assert.Contains("\n",rows[2][0]);}
        finally{File.Delete(path);}
    }
    [Theory][InlineData(false)][InlineData(true)]public void ExcelReadsSparseCellsSharedStringsAndRealDates(bool formulas)
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        try
        {
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Create))
            {
                void Part(string name,string text){using var writer=new StreamWriter(zip.CreateEntry(name).Open());writer.Write(text);}
                Part("xl/workbook.xml","<workbook xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet r:id='rId1'/></sheets></workbook>");
                Part("xl/_rels/workbook.xml.rels","<Relationships><Relationship Id='rId1' Target='worksheets/sheet1.xml'/></Relationships>");
                Part("xl/styles.xml","<styleSheet><cellXfs><xf numFmtId='0'/><xf numFmtId='14'/></cellXfs></styleSheet>");
                Part("xl/sharedStrings.xml","<sst><si><t>Medicine</t></si></sst>");
                Part("xl/worksheets/sheet1.xml","<worksheet><sheetData><row><c r='A1' t='s'><v>0</v></c><c r='C1' s='1'>"+(formulas?"<f>TODAY()</f>":"")+"<v>47000</v></c></row></sheetData></worksheet>");
            }
            if(formulas)Assert.Throws<InvalidDataException>(()=>ProductImportFile.Read(path));
            else{var rows=ProductImportFile.Read(path);Assert.Equal("Medicine",rows[0][0]);Assert.Equal("",rows[0][1]);Assert.Equal(DateTime.FromOADate(47000).ToString("yyyy-MM-dd"),rows[0][2]);}
        }
        finally{File.Delete(path);}
    }
    [Fact]public void OversizedImportsFailBeforeParsing()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".csv");
        try{using(var file=File.Create(path))file.SetLength(20*1024*1024+1);Assert.Throws<InvalidDataException>(()=>ProductImportFile.Read(path));}
        finally{File.Delete(path);}
    }
}
