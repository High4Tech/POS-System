using System.ComponentModel;
using System.Globalization;
using SupermarketPos.Domain.Pricing;
using SupermarketPos.Wpf.Localization;
namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class ProductEditViewModel:IDataErrorInfo
{
    public string Error=>"";
    public string this[string field]=>FieldError(field);
    public string FirstFieldError=>new[]{nameof(Name),nameof(Barcode),nameof(Price),nameof(VatPercent),nameof(Stock),nameof(PurchaseCost),nameof(CategoryId),nameof(MedicineUnit),nameof(UnitsPerStrip),nameof(MedicinePackStrips),nameof(StripPrice),nameof(UnitsPerPackage),nameof(PackagePrice),nameof(PackageCost),nameof(WarrantyMonths),nameof(WarrantyCount),nameof(WarrantyDate),nameof(MinimumStock),nameof(BatchLot),nameof(BatchExpiry)}.Select(FieldError).FirstOrDefault(e=>e.Length>0)??"";
    private string FieldError(string field)
    {
        var text=LocalizationManager.Instance;
        string Number(string value,bool optional=false,bool positive=false,bool whole=false,int precision=2)
        {
            if(string.IsNullOrWhiteSpace(value))return optional?"":text["Validation_Required"];
            return !decimal.TryParse(value,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)||n<0||positive&&n==0||whole&&(!int.TryParse(value,out var count)||count is <1 or >1000000)||!whole&&n!=decimal.Round(n,precision)?text["Common_InvalidNumber"]:"";
        }
        switch(field)
        {
            case nameof(Name):return string.IsNullOrWhiteSpace(Name)?text["Validation_Required"]:Name.Trim().Length>200||Name.Any(char.IsControl)?text["Validation_Text"]:"";
            case nameof(Barcode):return Barcode.Trim().Length>SupermarketPos.Domain.Entities.Product.MaxBarcodeLength||Barcode.Any(char.IsControl)?text["Pharmacy_InvalidBarcode"]:"";
            case nameof(Price):return Number(Price,IsPharmacy);
            case nameof(VatPercent):return IsPharmacy&&string.IsNullOrWhiteSpace(VatPercent)?"":!decimal.TryParse(VatPercent,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var vat)||vat is <0 or >100?text[string.IsNullOrWhiteSpace(VatPercent)?"Validation_Required":"Products_InvalidVat"]:"";
            case nameof(Stock):return IsPharmacy&&!IsNew?"":string.IsNullOrWhiteSpace(Stock)?TrackSerial&&IsNew?text["Validation_Required"]:"":!decimal.TryParse(Stock,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var stock)||stock<0||stock!=decimal.Round(stock,SellingMethod is "weight" or "volume"?3:0)?text["Purchase_QuantityInvalid"]:"";
            case nameof(CategoryId):return CategoryId==0&&!IsPharmacy&&!CategoryFromCatalog?text["Validation_Required"]:"";
            case nameof(WarrantyCount):
            case nameof(WarrantyMonths):return WarrantyEnabled&&WarrantyIsDuration&&(!WarrantyCounts.Contains(WarrantyCount)||WarrantyUnit is not ("days" or "months" or "years"))?text[WarrantyCount==0?"Validation_Required":"Common_InvalidNumber"]:"";
            case nameof(WarrantyDate):return WarrantyEnabled&&WarrantyIsFixed&&WarrantyDate is null?text["Validation_Required"]:"";
            case nameof(PurchaseCost):return Number(PurchaseCost,true);
            case nameof(MinimumStock):return Number(MinimumStock,true,precision:3);
            case nameof(MedicineUnit):return IsPharmacy&&MedicineUnit.Length==0&&(IsNew&&Stock.Length>0||!IsNew&&StockTracked)?text["Pharmacy_MissingUnit"]:"";
            case nameof(MedicinePackStrips):return IsPharmacy&&UsesStrips&&MedicinePackStrips.Length>0&&(!int.TryParse(MedicinePackStrips,out var packs)||packs<1||!int.TryParse(UnitsPerStrip,out var strip)||strip<1||packs>1000000/strip||packs*strip<=1)?text["Pharmacy_InvalidUnits"]:"";
            case nameof(UnitsPerStrip):return IsPharmacy&&UsesStrips?Number(UnitsPerStrip,positive:true,whole:true):"";
            case nameof(StripPrice):return IsPharmacy&&UsesStrips?Number(StripPrice,true,true):"";
            case nameof(UnitsPerPackage):return UsesPackaging?Number(UnitsPerPackage,positive:true,whole:true):"";
            case nameof(PackagePrice):return UsesPackaging?Number(PackagePrice,true,true):"";
            case nameof(PackageCost):return UsesPackaging?Number(PackageCost,true):"";
            case nameof(BatchLot):return "";
            case nameof(BatchExpiry):return TrackExpiry&&(IsNew&&decimal.TryParse(Stock,out var quantity)&&quantity>0||CanAssignBatch&&decimal.TryParse(BatchQuantity,out var assigned)&&assigned>0)&&BatchExpiry is null?text["Batch_ExpiryRequired"]:"";
            default:return "";
        }
    }
}
