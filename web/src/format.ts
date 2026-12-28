import type { ItemInput, Status, TruckModel } from "./api";

const brl = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });
export const money = (value: number) => brl.format(value);

export const statusLabel: Record<Status, string> = {
  Draft: "Draft", AwaitingApproval: "Awaiting approval", Approved: "Approved", Rejected: "Rejected",
};

/** Only a preview while typing. The total that counts is always the one the API returns. */
export function previewTotal(items: ItemInput[], models: TruckModel[], discountPercent: number) {
  const subtotal = items.reduce((sum, i) => sum + (models.find(m => m.id === i.modelId)?.price ?? 0) * i.quantity, 0);
  return subtotal * (1 - discountPercent / 100);
}
