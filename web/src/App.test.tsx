import { act, cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import App from "./App";
import { previewTotal } from "./format";

const models = [{ id: 1, name: "Urban 4x2", price: 420000 }];
const quote = {
  id: "q1", number: 7, customer: "Transportes Exemplo", status: "AwaitingApproval", discountPercent: 10, rejectionReason: null,
  subtotal: 420000, total: 378000, version: 3, items: [{ modelId: 1, modelName: "Urban 4x2", unitPrice: 420000, quantity: 1 }],
};
const answer = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status });
const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>();

beforeEach(() => {
  vi.stubGlobal("fetch", fetchMock);
  fetchMock.mockImplementation(async (url, init) => {
    if (url === "/api/models") return answer(models);
    if (url === "/api/reports/by-status") return answer([]);
    if (url.startsWith("/api/quotes?")) return answer({ items: [quote], total: 1 });
    if (url === "/api/quotes/q1") return answer(quote);
    if (url === "/api/quotes/q1/approve") return answer({ detail: "Someone else changed this quote. Reload it and try again." }, 409);
    if (url === "/api/quotes" && init?.method === "POST") return answer({ ...quote, status: "Draft" }, 201);
    throw new Error("unexpected " + url);
  });
});
afterEach(() => { cleanup(); vi.unstubAllGlobals(); fetchMock.mockReset(); });

test("shows the reason when the API refuses an approval, and sends the version", async () => {
  render(<App />);
  await userEvent.click(await screen.findByRole("button", { name: /Transportes Exemplo/ }));
  await userEvent.click(await screen.findByRole("button", { name: "Approve" }));
  expect((await screen.findByRole("alert")).textContent).toContain("Someone else changed this quote");
  const sent = fetchMock.mock.calls.find(([url]) => url.endsWith("/approve"))![1]!;
  expect(JSON.parse(sent.body as string).version).toBe(3);
});

test("creates a quote and warns when the discount needs a manager", async () => {
  render(<App />);
  await userEvent.click(screen.getByRole("button", { name: "New quote" }));
  await userEvent.type(screen.getByLabelText("Customer"), "Transportes Exemplo");
  await userEvent.clear(screen.getByLabelText("Discount (%)"));
  await userEvent.type(screen.getByLabelText("Discount (%)"), "10");
  expect(screen.getByText(/a manager has to approve/)).toBeTruthy();
  await userEvent.click(screen.getByRole("button", { name: "Save draft" }));
  expect(await screen.findByRole("heading", { name: "Quote 7" })).toBeTruthy();
});

test("a slow answer does not replace the form opened in the meantime", async () => {
  render(<App />);
  await userEvent.click(await screen.findByRole("button", { name: /Transportes Exemplo/ }));
  const approve = await screen.findByRole("button", { name: "Approve" });
  let finish!: (r: Response) => void;
  fetchMock.mockImplementationOnce(() => new Promise(resolve => { finish = resolve; }));
  await userEvent.click(approve);
  await userEvent.click(screen.getByRole("button", { name: "New quote" }));
  await act(async () => finish(answer({ ...quote, status: "Approved" })));
  expect(screen.getByRole("heading", { name: "New quote" })).toBeTruthy();
});

test("previews the total with the discount", () => {
  expect(previewTotal([{ modelId: 1, quantity: 2 }], models, 10)).toBe(756000);
});
