import { formatStatus } from "@/lib/format";

type StatusBadgeProps = {
  status: string;
};

export function StatusBadge({ status }: StatusBadgeProps) {
  const normalized = status.toUpperCase();
  const isProcessed = normalized === "PROCESSED";
  const isRejected = normalized === "REJECTED";

  const classes = isProcessed
    ? "border-emerald-400/30 bg-emerald-400/15 text-emerald-200"
    : isRejected
      ? "status-badge-rejected border-rose-400/30 bg-rose-400/15 text-rose-200"
      : "border-slate-400/20 bg-slate-400/10 text-slate-200";

  return (
    <span className={`inline-flex rounded-md border px-2.5 py-1 text-[11px] font-semibold uppercase tracking-[0.08em] ${classes}`}>
      {formatStatus(normalized)}
    </span>
  );
}
