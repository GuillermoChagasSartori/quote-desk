import { useCallback, useEffect, useState } from "react";
import { api, type Quote, type QuoteRow, type Status, type StatusSummary, type TruckModel } from "./api";
import { money, statusLabel } from "./format";
import { QuoteDetail } from "./QuoteDetail";
import { QuoteForm } from "./QuoteForm";

type Panel = { mode: "none" } | { mode: "new" } | { mode: "view" | "edit"; quote: Quote };
const pageSize = 20;

export default function App() {
  const [models, setModels] = useState<TruckModel[]>([]);
  const [rows, setRows] = useState<QuoteRow[] | null>(null);
  const [total, setTotal] = useState(0);
  const [summary, setSummary] = useState<StatusSummary[]>([]);
  const [status, setStatus] = useState<Status | "">("");
  const [page, setPage] = useState(1);
  const [panel, setPanel] = useState<Panel>({ mode: "none" });
  const [error, setError] = useState("");
  const [reload, setReload] = useState(0);

  const fail = useCallback((e: unknown) => setError(e instanceof Error ? e.message : "Something went wrong."), []);

  useEffect(() => { api.models().then(setModels).catch(fail); }, [fail]);

  useEffect(() => {
    let current = true; // ignores an old answer that arrives after the filter changed
    Promise.all([api.quotes(status, page), api.report()])
      .then(([list, report]) => { if (current) { setRows(list.items); setTotal(list.total); setSummary(report); } })
      .catch(e => { if (current) fail(e); });
    return () => { current = false; };
  }, [status, page, reload, fail]);

  async function open(id: string) {
    setError("");
    try { setPanel({ mode: "view", quote: await api.quote(id) }); } catch (e) { fail(e); }
  }

  function saved(quote: Quote) {
    setError("");
    // A slow answer must not replace what the user opened in the meantime.
    setPanel(current => current === panel ? { mode: "view", quote } : current);
    setReload(n => n + 1);
  }

  return (
    <main>
      <header>
        <h1>Quote Desk</h1>
        <button className="primary" onClick={() => { setError(""); setPanel({ mode: "new" }); }}>New quote</button>
      </header>

      <dl className="summary">
        {summary.map(s => <div key={s.status}><dt>{statusLabel[s.status]} ({s.quotes})</dt><dd>{money(s.total)}</dd></div>)}
      </dl>
      {error && <p role="alert" className="error">{error}</p>}

      <div className="columns">
        <section aria-label="Quotes">
          <label>Status{" "}
            <select value={status} onChange={e => { setStatus(e.target.value as Status | ""); setPage(1); }}>
              <option value="">All</option>
              {Object.entries(statusLabel).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>
          {rows === null ? <p>Loading…</p> : rows.length === 0 ? <p>No quotes here yet.</p> : (
            <ul className="rows">
              {rows.map(q => (
                <li key={q.id}>
                  <button onClick={() => open(q.id)}>
                    <strong>{q.number}. {q.customer}</strong>
                    <span>{statusLabel[q.status]}</span>
                    <span>{money(q.total)}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {total > pageSize && (
            <p className="actions">
              <button disabled={page === 1} onClick={() => setPage(page - 1)}>Previous</button>
              <span>Page {page} of {Math.ceil(total / pageSize)}</span>
              <button disabled={page * pageSize >= total} onClick={() => setPage(page + 1)}>Next</button>
            </p>
          )}
        </section>

        <section aria-label="Selected quote">
          {panel.mode === "none" && <p>Choose a quote or create a new one.</p>}
          {panel.mode === "new" && <QuoteForm key="new" models={models} onSaved={saved} onError={fail} />}
          {panel.mode === "edit" && <QuoteForm key={panel.quote.id} models={models} quote={panel.quote} onSaved={saved} onError={fail} />}
          {panel.mode === "view" && (
            <QuoteDetail quote={panel.quote} onChanged={saved} onError={fail}
              onEdit={() => setPanel({ mode: "edit", quote: panel.quote })} onReload={() => open(panel.quote.id)} />
          )}
        </section>
      </div>
    </main>
  );
}
