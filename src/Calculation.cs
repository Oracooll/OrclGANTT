using System.Globalization;
namespace OrclGANTT;
internal static class Calculation
{
    internal static Func<Row,decimal> Parse(Prefs p)
    {
        string s=p.Expression?.ToLowerInvariant()??"";
        FormatException Invalid()=>new(L.T("Check formula and thresholds.","Проверете формулата и границите."));
        if(s.Length>200||p.Low>p.High)throw Invalid();
        int i=0;
        bool Take(char c)
        {
            while(i<s.Length&&char.IsWhiteSpace(s[i]))i++;
            if(i==s.Length||s[i]!=c)return false;
            i++;return true;
        }
        Func<Row,decimal> Atom()
        {
            if(Take('-')){var x=Atom();return r=>-x(r);}
            if(Take('(')){var x=Sum();if(!Take(')'))throw Invalid();return x;}
            int start=i;
            while(i<s.Length&&(char.IsAsciiLetterOrDigit(s[i])||s[i]=='.'))i++;
            string k=s[start..i];
            if(decimal.TryParse(k,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number))return _=>number;
            return k switch{
                "days"=>r=>r.Job.Days,"progress"=>r=>r.Job.Progress,"expected"=>r=>r.Expected,
                "slack"=>r=>r.Slack,"cost"=>r=>r.Job.Cost,"number"=>r=>r.Job.Number,
                "variance"=>r=>r.Job.BaseFinish is DateTime d?(r.Finish-d).Days:0,
                _=>throw Invalid()};
        }
        Func<Row,decimal> Product()
        {
            var value=Atom();
            while(Take('*')||Take('/')){
                var op=s[i-1];var left=value;var right=Atom();
                value=r=>op=='*'?left(r)*right(r):left(r)/right(r);
            }
            return value;
        }
        Func<Row,decimal> Sum()
        {
            var value=Product();
            while(Take('+')||Take('-')){
                var op=s[i-1];var left=value;var right=Product();
                value=r=>op=='+'?left(r)+right(r):left(r)-right(r);
            }
            return value;
        }
        var result=Sum();if(i!=s.Length)throw Invalid();return result;
    }
    public static void Apply(Row r,Prefs p,Func<Row,decimal> fn)
    {
        try{
            var value=fn(r);
            r.Formula=value.ToString("0.####");
            r.Indicator=value<p.Low?"▼":value<p.High?"●":"▲";
        }catch(ArithmeticException e){r.Formula=e is DivideByZeroException?"#DIV/0":"#NUM";r.Indicator="!";}
    }
}
public partial class MainWindow
{
    void EditFormula()
    {
        var p=Plan.Settings;var f=new Form(this,"Formula");
        var expr=f.Text("Expression",p.Expression);
        f.Hint("Days, Progress, Expected, Slack, Cost, Number, Variance   •   + − * / ( )   •   1.25");
        f.Hint(L.T("Variance is zero without a baseline. Use a period for decimals.","Без базов план Variance е нула. Използвайте точка за дробни числа."));
        var low=f.Text("Lower threshold",p.Low.ToString());
        var high=f.Text("Upper threshold",p.High.ToString());
        f.Hint(L.T("▼ below lower   ● between   ▲ at or above upper","▼ под долната   ● между двете   ▲ от горната нагоре"));
        var show=f.Check("Show columns",true);
        f.ShowForm(()=>{
            var cols=p.Columns;
            if(show.IsChecked==true)foreach(var key in new[]{"Formula","Indicator"})
                if(!Fields.Parse(cols).Any(c=>c.Key==key))cols+=","+key+":105";
            Configure(p with{Expression=expr.Text,Low=decimal.Parse(low.Text.Replace(',','.')),High=decimal.Parse(high.Text.Replace(',','.')),Columns=cols});
        });
    }
}
