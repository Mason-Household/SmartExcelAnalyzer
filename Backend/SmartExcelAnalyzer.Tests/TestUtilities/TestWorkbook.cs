using System.Text;
using OfficeOpenXml;
using Microsoft.AspNetCore.Http;

namespace SmartExcelAnalyzer.Tests.TestUtilities;

public static class TestWorkbook
{
    /// <summary>An .xlsx with a Name and Amount column and one row per name.</summary>
    public static IFormFile WithNames(string fileName, params string[] names)
    {
        ExcelPackage.License.SetNonCommercialPersonal("SmartExcelAnalyzer tests");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var package = new ExcelPackage();
        var sheet = package.Workbook.Worksheets.Add("Sheet1");
        sheet.Cells["A1"].Value = "Name";
        sheet.Cells["B1"].Value = "Amount";
        for (var i = 0; i < names.Length; i++)
        {
            sheet.Cells[i + 2, 1].Value = names[i];
            sheet.Cells[i + 2, 2].Value = (i + 1) * 10;
        }
        var bytes = package.GetAsByteArray();
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "fileToUpload", fileName);
    }
}
