import { useState, type FormEvent } from "react";
import { api, type ItemInput, type Quote, type TruckModel } from "./api";
import { money, previewTotal } from "./format";

type Props = { models: TruckModel[]; quote?: Quote; onSaved: (q: Quote) => void; onError: (e: unknown) => void };

export function QuoteForm({ models, quote, onSaved, onError }: Props) {
  const [customer, setCustomer] = useState(quote?.customer ?? "");
  const [discount, setDiscount] = useState(quote?.discountPercent ?? 0);
  const [items, setItems] = useState<ItemInput[]>(quote?.items.map(({ modelId, quantity }) => ({ modelId, quantity })) ?? [{ modelId: 1, quantity: 1 }]);
  const [saving, setSaving] = useState(false);

  const change = (index: number, part: Partial<ItemInput>) => setItems(items.map((item, i) => i === index ? { ...item, ...part } : item));

  async function save(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    const input = { customer, discountPercent: discount, items, version: quote?.version };
    try { onSaved(quote ? await api.update(quote.id, input) : await api.create(input)); }
    catch (e) { onError(e); setSaving(false); }
  }

  return (
    <form onSubmit={save}>
      <h2>{quote ? `Edit quote ${quote.number}` : "New quote"}</h2>
      <label>Customer<input required maxLength={200} value={customer} onChange={e => setCustomer(e.target.value)} /></label>
      {items.map((item, i) => (
        <fieldset key={i}>
          <legend>Truck {i + 1}</legend>
          <label>Model
            <select value={item.modelId} onChange={e => change(i, { modelId: Number(e.target.value) })}>
              {models.map(m => <option key={m.id} value={m.id}>{m.name}, {money(m.price)}</option>)}
            </select>
          </label>
          <label>Quantity<input type="number" min={1} max={500} required value={item.quantity || ""} onChange={e => change(i, { quantity: Number(e.target.value) })} /></label>
          {items.length > 1 && <button type="button" onClick={() => setItems(items.filter((_, n) => n !== i))}>Remove</button>}
        </fieldset>
      ))}
      <button type="button" onClick={() => setItems([...items, { modelId: 1, quantity: 1 }])}>Add truck</button>
      <label>Discount (%)<input type="number" min={0} max={15} step={0.01} value={discount} onChange={e => setDiscount(Number(e.target.value))} /></label>
      {discount > 5 && <p className="hint">Above 5%, a manager has to approve this quote.</p>}
      <p>Estimated total: <strong>{money(previewTotal(items, models, discount))}</strong></p>
      <button className="primary" disabled={saving || models.length === 0}>{saving ? "Saving…" : "Save draft"}</button>
    </form>
  );
}
