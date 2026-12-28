import { useState } from "react";
import { api, type Action, type Quote } from "./api";
import { money, statusLabel } from "./format";

type Props = { quote: Quote; onChanged: (q: Quote) => void; onError: (e: unknown) => void; onEdit: () => void; onReload: () => void };

export function QuoteDetail({ quote, onChanged, onError, onEdit, onReload }: Props) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  async function act(action: Action) {
    setBusy(true);
    try { onChanged(await api.act(quote, action, reason)); } catch (e) { onError(e); } finally { setBusy(false); }
  }

  return (
    <article>
      <h2>Quote {quote.number}</h2>
      <p>{quote.customer} · <strong>{statusLabel[quote.status]}</strong></p>
      <table>
        <thead><tr><th>Truck</th><th>Qty</th><th>Unit price</th></tr></thead>
        <tbody>{quote.items.map((i, n) => <tr key={n}><td>{i.modelName}</td><td>{i.quantity}</td><td>{money(i.unitPrice)}</td></tr>)}</tbody>
      </table>
      <p>Subtotal {money(quote.subtotal)}, discount {quote.discountPercent}%</p>
      <p className="total">{money(quote.total)}</p>
      {quote.rejectionReason && <p className="hint">Rejected: {quote.rejectionReason}</p>}
      {quote.status === "AwaitingApproval" && <label>Reason, if rejecting<input value={reason} maxLength={500} onChange={e => setReason(e.target.value)} /></label>}
      <div className="actions">
        {quote.status === "Draft" && <><button className="primary" disabled={busy} onClick={() => act("submit")}>Submit</button><button disabled={busy} onClick={onEdit}>Edit</button></>}
        {quote.status === "AwaitingApproval" && <><button className="primary" disabled={busy} onClick={() => act("approve")}>Approve</button><button disabled={busy || !reason.trim()} onClick={() => act("reject")}>Reject</button></>}
        {quote.status === "Approved" && <a href={`/api/quotes/${quote.id}/proposal`} target="_blank" rel="noreferrer">Open proposal</a>}
        <button disabled={busy} onClick={onReload}>Reload</button>
      </div>
    </article>
  );
}
