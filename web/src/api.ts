export type Status = "Draft" | "AwaitingApproval" | "Approved" | "Rejected";
export type TruckModel = { id: number; name: string; price: number };
export type ItemInput = { modelId: number; quantity: number };
export type QuoteInput = { customer: string; discountPercent: number; items: ItemInput[]; version?: number };
export type QuoteRow = { id: string; number: number; customer: string; status: Status; total: number };
export type Quote = QuoteRow & {
  discountPercent: number; rejectionReason: string | null; subtotal: number; version: number;
  items: { modelId: number; modelName: string; unitPrice: number; quantity: number }[];
};
export type StatusSummary = { status: Status; quotes: number; total: number };
export type Action = "submit" | "approve" | "reject";

/** The API explains refusals in the "detail" field; show that text to the user. */
async function call<T>(path: string, method = "GET", body?: unknown): Promise<T> {
  const response = await fetch("/api" + path, {
    method,
    headers: body ? { "Content-Type": "application/json" } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    throw new Error(problem?.detail ?? `The server answered ${response.status}.`);
  }
  return response.json() as Promise<T>;
}

export const api = {
  models: () => call<TruckModel[]>("/models"),
  quotes: (status: Status | "", page: number) =>
    call<{ items: QuoteRow[]; total: number }>(`/quotes?page=${page}${status && `&status=${status}`}`),
  quote: (id: string) => call<Quote>(`/quotes/${id}`),
  create: (input: QuoteInput) => call<Quote>("/quotes", "POST", input),
  update: (id: string, input: QuoteInput) => call<Quote>(`/quotes/${id}`, "PUT", input),
  act: (quote: Quote, action: Action, reason?: string) =>
    call<Quote>(`/quotes/${quote.id}/${action}`, "POST", { version: quote.version, reason }),
  report: () => call<StatusSummary[]>("/reports/by-status"),
};
