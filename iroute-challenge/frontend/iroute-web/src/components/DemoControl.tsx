"use client";

import { useEffect, useState } from "react";
import { Modal } from "@/components/Modal";
import { ApiError, getDemoResetStatus, resetDemo } from "@/services/api";
import type { DemoResetStatus } from "@/types/api";

type View = "status" | "confirm" | "success";

const defaultError = "No fue posible completar el control de demostración.";

export function DemoControl() {
  const [status, setStatus] = useState<DemoResetStatus | null>(null);
  const [isOpen, setIsOpen] = useState(false);
  const [view, setView] = useState<View>("status");
  const [confirmed, setConfirmed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [progress, setProgress] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const refreshStatus = async () => {
    setError(null);
    try {
      const nextStatus = await getDemoResetStatus();
      setStatus(nextStatus);
      return nextStatus;
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        setStatus(null);
        return null;
      }

      setError(err instanceof Error ? err.message : defaultError);
      return null;
    }
  };

  useEffect(() => {
    void refreshStatus();
  }, []);

  const openControl = async () => {
    setView("status");
    setConfirmed(false);
    setProgress(null);
    setIsOpen(true);
    await refreshStatus();
  };

  const closeControl = () => {
    if (!busy) {
      setIsOpen(false);
      setView("status");
      setConfirmed(false);
      setProgress(null);
      setError(null);
    }
  };

  const prepareReset = async () => {
    if (!confirmed || busy) {
      return;
    }

    setBusy(true);
    setError(null);
    try {
      setProgress("Verificando datos…");
      const latestStatus = await refreshStatus();
      if (!latestStatus?.canReset) {
        setView("status");
        return;
      }

      setProgress("Preparando nueva demostración…");
      await resetDemo();

      setProgress("Comprobando el resultado…");
      const finalStatus = await refreshStatus();
      if (!finalStatus?.isReadyForProcessing) {
        throw new Error("El reinicio terminó, pero no se pudo confirmar el estado final de iRoute.");
      }

      setView("success");
      window.dispatchEvent(new Event("iroute-demo-reset"));
    } catch (err) {
      setError(err instanceof Error ? err.message : defaultError);
    } finally {
      setBusy(false);
      setProgress(null);
    }
  };

  if (!status) {
    return null;
  }

  const currentState = status.isReadyForProcessing
    ? "Disponible"
    : status.canReset
      ? "Procesado"
      : "Revisión requerida";

  return (
    <>
      <button
        type="button"
        onClick={() => void openControl()}
        aria-label="Control de demostración"
        title="Control de demostración"
        data-testid="demo-control-trigger"
        className="inline-flex size-9 items-center justify-center rounded-md border border-slate-700 text-slate-200 transition hover:bg-slate-800 focus-visible:outline-cyan-400"
      >
        <span aria-hidden="true" className="text-base leading-none">⚙</span>
      </button>

      {isOpen ? (
        <Modal
          title="⚙ Control de demostración"
          description="Prepara únicamente los datos de la demostración local para procesar de nuevo el CSV oficial."
          onClose={closeControl}
          footer={
            view === "confirm" ? (
              <>
                <button type="button" onClick={() => setView("status")} disabled={busy} className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800 disabled:cursor-not-allowed disabled:opacity-60">Cancelar</button>
                <button type="button" onClick={() => void prepareReset()} disabled={!confirmed || busy} className="inline-flex h-9 items-center gap-2 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60">
                  {busy ? <span aria-hidden="true" className="size-3 animate-spin rounded-full border-2 border-slate-950/40 border-t-slate-950" /> : null}
                  Confirmar reinicio
                </button>
              </>
            ) : view === "success" ? (
              <button type="button" onClick={closeControl} className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300">Cerrar</button>
            ) : (
              <>
                <button type="button" onClick={() => void refreshStatus()} disabled={busy} className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800 disabled:cursor-not-allowed disabled:opacity-60">Actualizar estado</button>
                <button type="button" onClick={() => { setConfirmed(false); setView("confirm"); }} disabled={!status.canReset || busy} className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60">Preparar nueva demostración</button>
              </>
            )
          }
        >
          {view === "confirm" ? (
            <div className="space-y-4 text-sm text-slate-300">
              <div className="rounded-lg border border-amber-400/30 bg-amber-400/10 p-4 leading-6 text-amber-100">
                <p><span className="font-semibold">Archivo:</span> transactions_31072026.csv</p>
                <p className="mt-2">Se eliminarán únicamente el registro de procesamiento correspondiente y sus 9960 transacciones almacenadas.</p>
                <p className="mt-2">No se eliminarán el CSV, la base de datos, las tablas, las migraciones ni otros procesamientos.</p>
              </div>
              <label className="flex cursor-pointer items-start gap-3 rounded-lg border border-slate-700 bg-slate-950/50 p-3 text-slate-200">
                <input type="checkbox" checked={confirmed} onChange={(event) => setConfirmed(event.target.checked)} disabled={busy} data-testid="demo-reset-confirmation" className="mt-0.5 size-4 accent-cyan-400" />
                <span>Comprendo que se eliminarán únicamente los datos de esta demostración.</span>
              </label>
            </div>
          ) : view === "success" ? (
            <div className="rounded-lg border border-emerald-400/30 bg-emerald-400/10 p-4 text-sm leading-6 text-emerald-100">
              <p className="font-semibold">✓ iRoute quedó listo para una nueva demostración.</p>
              <dl className="mt-3 grid gap-x-4 gap-y-1 sm:grid-cols-[auto_1fr]">
                <dt className="text-emerald-200/80">ProcessedFiles:</dt><dd>0</dd>
                <dt className="text-emerald-200/80">Transactions:</dt><dd>0</dd>
                <dt className="text-emerald-200/80">CSV disponible:</dt><dd>transactions_31072026.csv</dd>
                <dt className="text-emerald-200/80">Migraciones:</dt><dd>conservadas</dd>
                <dt className="text-emerald-200/80">Archivo físico:</dt><dd>intacto</dd>
              </dl>
            </div>
          ) : (
            <div className="space-y-4 text-sm">
              <div className="rounded-lg border border-slate-800 bg-slate-950/50 p-4">
                <h3 className="font-semibold text-slate-100">Estado actual de iRoute</h3>
                <dl className="mt-3 grid gap-x-4 gap-y-2 text-slate-300 sm:grid-cols-[auto_1fr]">
                  <dt className="text-slate-400">Archivo oficial</dt><dd>{status.fileName}</dd>
                  <dt className="text-slate-400">Estado</dt><dd>{currentState}</dd>
                  <dt className="text-slate-400">ID del procesamiento</dt><dd>{status.processingId ?? "—"}</dd>
                  <dt className="text-slate-400">Total de transacciones</dt><dd>{status.totalTransactions}</dd>
                  <dt className="text-slate-400">Transacciones aprobadas</dt><dd>{status.approvedTransactions}</dd>
                  <dt className="text-slate-400">Transacciones rechazadas</dt><dd>{status.rejectedTransactions}</dd>
                  <dt className="text-slate-400">CSV físico</dt><dd>{status.physicalFileExists ? "Existe en input" : "No encontrado"}</dd>
                  <dt className="text-slate-400">Migraciones</dt><dd>{status.migrationCount === null ? "Conservadas" : `Conservadas (${status.migrationCount})`}</dd>
                </dl>
              </div>
              <p className={`rounded-lg border p-3 leading-6 ${status.canReset || status.isReadyForProcessing ? "border-cyan-400/30 bg-cyan-400/10 text-cyan-100" : "border-amber-400/30 bg-amber-400/10 text-amber-100"}`}>{status.message}</p>
            </div>
          )}

          {progress ? (
            <p aria-live="polite" className="mt-4 flex items-center gap-2 text-sm text-cyan-100"><span aria-hidden="true" className="size-3 animate-spin rounded-full border-2 border-cyan-100/40 border-t-cyan-300" />{progress}</p>
          ) : null}
          {error ? <p role="alert" className="mt-4 rounded-lg border border-rose-400/30 bg-rose-400/10 p-3 text-sm text-rose-100">{error}</p> : null}
        </Modal>
      ) : null}
    </>
  );
}
