import { useState, useEffect } from "react";
import { api, ZarReport, CurrencySummary } from "../api";

const COUNTRY_FOR_CURRENCY: Record<string, string> = {
  ZAR:"ZA", NAD:"NA", LSL:"LS", SZL:"SZ", BWP:"BW", ZWL:"ZW",
  MZN:"MZ", ZMW:"ZM", TZS:"TZ", AOA:"AO", CDF:"CD", MGA:"MG",
  MWK:"MW", MUR:"MU", SCR:"SC", UGX:"UG", USD:"US",
};

export default function Reports() {
  const [report, setReport]   = useState<ZarReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError]     = useState("");

  useEffect(() => {
    api.reports.zar()
      .then(r => { setReport(r); setLoading(false); })
      .catch(e => { setError(e.message); setLoading(false); });
  }, []);

  const fmt = (n: number) => n.toLocaleString("en-ZA", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

  if (loading) return <div className="loading-state">Loading report…</div>;
  if (error)   return <div style={{ padding: 32 }}><div className="error-box">{error}</div></div>;
  if (!report) return null;

  const sorted = [...report.perCurrencySummary].sort((a, b) => b.totalInZar - a.totalInZar);
  const maxZar = sorted[0]?.totalInZar ?? 1;

  return (
    <div style={{ padding: 32, maxWidth: 900 }}>
      <div style={{ marginBottom: 28 }}>
        <h1 style={{ fontFamily: "var(--font-display)", fontSize: 28, fontWeight: 700,
          color: "var(--text-primary)", margin: 0 }}>ZAR Report</h1>
        <p style={{ color: "var(--text-muted)", fontSize: 14, margin: "4px 0 0" }}>
          All AMROD order values converted to South African Rand
        </p>
      </div>

      {/* Grand total hero */}
      <div style={{
        background: "linear-gradient(135deg, var(--accent) 0%, #d4a017 100%)",
        borderRadius: 16, padding: "28px 32px", marginBottom: 28,
        display: "flex", alignItems: "center", justifyContent: "space-between",
      }}>
        <div>
          <div style={{ fontSize: 13, fontWeight: 600, color: "rgba(0,0,0,0.6)",
            textTransform: "uppercase", letterSpacing: "0.08em", marginBottom: 8 }}>
            Grand Total (ZAR)
          </div>
          <div style={{ fontFamily: "var(--font-display)", fontSize: 42, fontWeight: 800,
            color: "#000", letterSpacing: "-1px", lineHeight: 1 }}>
            R {fmt(report.grandTotalZar)}
          </div>
        </div>
        <div style={{ textAlign: "right" }}>
          <div style={{ fontSize: 13, color: "rgba(0,0,0,0.5)", marginBottom: 4 }}>Currencies</div>
          <div style={{ fontSize: 28, fontWeight: 700, color: "#000" }}>
            {report.perCurrencySummary.length}
          </div>
        </div>
      </div>

      {/* Currency breakdown */}
      <div className="table-card">
        <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--border)",
          fontWeight: 600, fontSize: 14, color: "var(--text-primary)" }}>
          Currency Breakdown
        </div>

        {sorted.map((row: CurrencySummary, i) => {
          const pct = (row.totalInZar / maxZar) * 100;
          return (
            <div key={row.currencyCode} style={{
              padding: "18px 20px",
              borderBottom: i < sorted.length - 1 ? "1px solid var(--border-subtle)" : "none",
            }}>
              <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 10 }}>
                <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
                  {/* Currency badge */}
                  <span className="currency-badge" style={{ fontSize: 13, padding: "4px 12px" }}>
                    {row.currencyCode}
                  </span>
                  <div>
                    <div style={{ fontSize: 14, fontWeight: 600, color: "var(--text-primary)" }}>
                      {row.orderCount.toLocaleString()} orders
                    </div>
                    <div style={{ fontSize: 12, color: "var(--text-muted)" }}>
                      Original: {fmt(row.totalOriginalAmount)} {row.currencyCode}
                      {row.currencyCode !== "ZAR" && (
                        <span style={{ marginLeft: 8, color: "var(--text-muted)" }}>
                          @ {row.exchangeRateUsed.toFixed(4)} ZAR
                        </span>
                      )}
                    </div>
                  </div>
                </div>
                <div style={{ textAlign: "right" }}>
                  <div style={{ fontFamily: "var(--font-mono)", fontSize: 16, fontWeight: 700,
                    color: "var(--text-primary)" }}>
                    R {fmt(row.totalInZar)}
                  </div>
                  <div style={{ fontSize: 12, color: "var(--text-muted)" }}>
                    {((row.totalInZar / report.grandTotalZar) * 100).toFixed(1)}% of total
                  </div>
                </div>
              </div>
              {/* Bar */}
              <div style={{ height: 6, background: "var(--bg)", borderRadius: 3, overflow: "hidden" }}>
                <div style={{
                  height: "100%", width: `${pct}%`, borderRadius: 3,
                  background: `hsl(${40 + i * 20}, 80%, 55%)`,
                  transition: "width 0.6s ease",
                }} />
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
