namespace SupermarketPos.Domain.Common;

public static class ProductSearch
{
    // Spelling suggestions are only candidates for explicit selection, never duplicate identities.
    public static bool Similar(string text,string query)
    {
        if(query.Length<4||query.Length>150)return false;
        var words=Words(text).Take(40).ToArray();
        return Words(query).Take(8).All(term=>words.Any(word=>word.Contains(term,StringComparison.Ordinal)||Near(word,term)));
    }
    private static IEnumerable<string> Words(string value)=>new string(value.ToLowerInvariant().Select(c=>char.IsLetterOrDigit(c)?c:' ').ToArray()).Split(' ',StringSplitOptions.RemoveEmptyEntries);
    private static bool Near(string a,string b)
    {
        var limit=b.Length>=6?2:1;
        if(b.Length<4||a.Length>64||Math.Abs(a.Length-b.Length)>limit)return false;
        var previous=Enumerable.Range(0,b.Length+1).ToArray();var current=new int[b.Length+1];
        for(var i=1;i<=a.Length;i++)
        {
            current[0]=i;var minimum=i;
            for(var j=1;j<=b.Length;j++){current[j]=Math.Min(Math.Min(previous[j]+1,current[j-1]+1),previous[j-1]+(a[i-1]==b[j-1]?0:1));minimum=Math.Min(minimum,current[j]);}
            if(minimum>limit)return false;
            (previous,current)=(current,previous);
        }
        return previous[b.Length]<=limit;
    }
}
