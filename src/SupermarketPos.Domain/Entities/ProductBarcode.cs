namespace SupermarketPos.Domain.Entities;

// A reusable trade-item code, never an individual device's serial or IMEI.
public sealed class ProductBarcode
{
    public int Id{get;private set;}
    public int ProductId{get;private set;}
    public string Code{get;private set;}="";
    public string Unit{get;private set;}="";
    private ProductBarcode(){}
    internal ProductBarcode(string code,string unit){Code=code;Unit=unit;}
    internal void SetUnit(string unit)=>Unit=unit;
}
