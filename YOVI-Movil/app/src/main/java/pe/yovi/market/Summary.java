package pe.yovi.market;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import org.json.*;

final class Summary {
    static final String[] PERIODS={"today","yesterday","week","month"};
    static final String[] LABELS={"Hoy","Ayer","Semana","Mes"};
    private static final Locale PERU = new Locale("es","PE");
    final JSONObject raw,report;
    final String range;
    final int period;
    final JSONArray boxes,low,dated,holds;

    static Summary load(LocalApi client,int period) throws Exception {
        String url=period==0?"v1/owner/today":"v1/owner/profit?period="+PERIODS[period];
        return new Summary(client.get(url),period);
    }

    Summary(JSONObject data,int period) throws Exception {
        this.period=period;
        raw=data;
        report=data.getJSONObject("report");
        for(String k:new String[]{"revenue","netProfit","grossProfit","expensesTotal","cost","waste","cash","yape","plin","credit","card","otherWallet"})
            amount(report,k);
        amount(data,"estimate");
        amount(data,"percent");
        String from=data.getString(period==0?"day":"from"),to=period==0?from:data.getString("to");
        range=from.equals(to)?date(to):date(from)+" – "+date(to);
        boxes=data.optJSONArray("boxes");
        low=data.optJSONArray("low");
        dated=data.optJSONArray("dated");
        holds=data.optJSONArray("holds");
        if(period==0){
            if(boxes==null||low==null||dated==null||holds==null)throw new JSONException("Faltan los datos del día.");
            amount(data,"expected");
        }
    }
    static String date(String text){
        return LocalDate.parse(text).format(DateTimeFormatter.ofPattern("d MMM yyyy",PERU));
    }
    static BigDecimal amount(JSONObject obj,String k){
        return new BigDecimal(obj.optString(k,"")).setScale(2,RoundingMode.UNNECESSARY);
    }
    static String money(BigDecimal n){
        return (n.signum()<0?"− ":"")+"S/ "+String.format(Locale.US,"%,.2f",n.abs());
    }
    static String amountText(JSONObject o,String k){return money(amount(o,k));}
    String value(String k){return amountText(report,k);}
    String rate(){return amount(raw,"percent").stripTrailingZeros().toPlainString()+" %";}
    boolean missingCosts(){return report.optInt("linesWithoutCost")>0;}
}
