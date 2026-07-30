"use client";

import { useEffect, useMemo, useState } from "react";
import { useParams } from "next/navigation";
import {
  ApiError,
  getFileDetail,
  updateTransactionAmount,
} from "@/services/api";
import type { FileDetailResponse, TransactionRecord } from "@/types/api";
import { formatAmount, formatDateTime, formatStatus } from "@/lib/format";
import { Modal } from "@/components/Modal";
import { Pagination } from "@/components/Pagination";
import { StatCard } from "@/components/StatCard";
import { StatusBadge } from "@/components/StatusBadge";

export default function FileDetailPage() {
  const params = useParams<{ id: string }>();
  const fileId = Number(params.id);

  const [detail, setDetail] = useState<FileDetailResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [status, setStatus] = useState("");
  const [accountInput, setAccountInput] = useState("");
  const [appliedAccount, setAppliedAccount] = useState("");
  const [editingTransaction, setEditingTransaction] = useState<TransactionRecord | null>(null);
  const [newAmount, setNewAmount] = useState("");
  const [saving, setSaving] = useState(false);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const currentTransactions = detail?.transactions.items ?? [];

  const loadDetail = async () => {
    if (!Number.isFinite(fileId)) {
      setError("El identificador del archivo no es válido.");
      setLoading(false);
      return;
    }

    setLoading(true);
    setError(null);

    try {
      const response = await getFileDetail(fileId, {
        page,
        pageSize,
        status: status || undefined,
        account: appliedAccount || undefined,
      });
      setDetail(response);
    } catch (err) {
      setError(err instanceof Error ? err.message : "No fue posible cargar el detalle.");
      setDetail(null);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadDetail();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [fileId, page, pageSize, status, appliedAccount]);

  const openEditor = (transaction: TransactionRecord) => {
    setEditingTransaction(transaction);
    setNewAmount(transaction.rawAmount ?? transaction.amount?.toString() ?? "");
  };

  const closeEditor = () => {
    setEditingTransaction(null);
    setNewAmount("");
  };

  const handleSaveAmount = async () => {
    if (!editingTransaction) {
      return;
    }

    const parsed = Number(newAmount);
    if (!Number.isFinite(parsed) || parsed < 0) {
      setError("Ingresa un monto válido mayor o igual a cero.");
      return;
    }

    setSaving(true);
    setError(null);

    try {
      const updated = await updateTransactionAmount(editingTransaction.id, { amount: parsed });
      setSuccessMessage(
        `La transacción ${updated.id} quedó ${formatStatus(updated.status)} con monto ${formatAmount(updated.amount)}.`,
      );
      closeEditor();
      await loadDetail();
    } catch (err) {
      setError(err instanceof ApiError || err instanceof Error ? err.message : "No se pudo corregir el monto.");
    } finally {
      setSaving(false);
    }
  };

  const displayedPage = detail?.transactions.page ?? page;
  const displayedTotalPages = detail?.transactions.totalPages ?? 1;
  const totalItems = detail?.transactions.totalItems ?? 0;

  const filteredLabel = useMemo(() => {
    const filters = [
      status ? `estado ${status}` : null,
      appliedAccount ? `cuenta ${appliedAccount}` : null,
    ].filter(Boolean);

    return filters.length > 0 ? filters.join(" y ") : "sin filtros";
  }, [appliedAccount, status]);

  const applyAccountFilter = () => {
    setPage(1);
    setAppliedAccount(accountInput.trim());
  };

  const clearFilters = () => {
    setPage(1);
    setPageSize(10);
    setStatus("");
    setAccountInput("");
    setAppliedAccount("");
  };

  return (
    <div className="space-y-8">
      <section className="rounded-[2rem] border border-white/10 bg-white/5 p-8 shadow-2xl shadow-slate-950/40">
        <div className="space-y-4">
          <div className="inline-flex rounded-full border border-cyan-400/20 bg-cyan-400/10 px-4 py-1 text-xs font-semibold uppercase tracking-[0.3em] text-cyan-200">
            Detalle del archivo
          </div>
          <h2 className="text-4xl font-semibold tracking-tight text-white">
            Revisa las transacciones y corrige montos sin salir de la pantalla.
          </h2>
          <p className="max-w-3xl text-base leading-7 text-slate-300">
            Esta vista consulta <code className="rounded bg-white/10 px-1.5 py-0.5">GET /files/{`{id}`}</code>,
            filtra por estado o cuenta y permite reprocesar mediante{" "}
            <code className="rounded bg-white/10 px-1.5 py-0.5">POST /transactions/{`{id}`}</code>.
          </p>
        </div>

        <div className="mt-6 grid gap-4 md:grid-cols-3">
          <StatCard
            label="Archivo"
            value={detail?.file.fileName ?? `#${Number.isFinite(fileId) ? fileId : "-"}`}
            hint={`Mostrando ${filteredLabel}`}
          />
          <StatCard
            label="Procesadas"
            value={detail?.file.processedRecords ?? 0}
            hint="Contador actualizado por el backend"
          />
          <StatCard
            label="Rechazadas"
            value={detail?.file.rejectedRecords ?? 0}
            hint={`Total de ${detail?.file.totalRecords ?? 0} registros`}
          />
        </div>
      </section>

      <section className="rounded-[2rem] border border-white/10 bg-slate-950/60 p-6 shadow-xl shadow-slate-950/30">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div>
            <h3 className="text-xl font-semibold text-white">Filtros</h3>
            <p className="mt-1 text-sm text-slate-400">
              El paginado se mueve del lado del backend y la búsqueda por cuenta usa
              coincidencia parcial.
            </p>
          </div>

          <button
            type="button"
            onClick={() => void loadDetail()}
            className="rounded-full border border-white/10 px-4 py-2 text-sm text-slate-200 transition hover:bg-white/10"
          >
            Recargar
          </button>
        </div>

        <div className="mt-5 grid gap-4 lg:grid-cols-[1.1fr_1fr_1fr_auto]">
          <label className="space-y-2">
            <span className="text-sm text-slate-300">Estado</span>
            <select
              value={status}
              onChange={(event) => {
                setPage(1);
                setStatus(event.target.value);
              }}
              className="w-full rounded-2xl border border-white/10 bg-slate-900 px-4 py-3 text-slate-100 outline-none transition focus:border-cyan-400"
            >
              <option value="">Todos</option>
              <option value="PROCESSED">PROCESSED</option>
              <option value="REJECTED">REJECTED</option>
            </select>
          </label>

          <label className="space-y-2">
            <span className="text-sm text-slate-300">Buscar por cuenta</span>
            <input
              value={accountInput}
              onChange={(event) => setAccountInput(event.target.value)}
              onKeyDown={(event) => {
                if (event.key === "Enter") {
                  applyAccountFilter();
                }
              }}
              placeholder="Ej. 2000009951"
              className="w-full rounded-2xl border border-white/10 bg-slate-900 px-4 py-3 text-slate-100 outline-none transition placeholder:text-slate-500 focus:border-cyan-400"
            />
          </label>

          <label className="space-y-2">
            <span className="text-sm text-slate-300">Tamaño de página</span>
            <select
              value={pageSize}
              onChange={(event) => {
                setPage(1);
                setPageSize(Number(event.target.value));
              }}
              className="w-full rounded-2xl border border-white/10 bg-slate-900 px-4 py-3 text-slate-100 outline-none transition focus:border-cyan-400"
            >
              <option value={10}>10</option>
              <option value={20}>20</option>
              <option value={50}>50</option>
            </select>
          </label>

          <div className="flex flex-wrap gap-3 lg:justify-end">
            <button
              type="button"
              onClick={applyAccountFilter}
              className="rounded-full bg-cyan-400 px-4 py-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
            >
              Buscar
            </button>
            <button
              type="button"
              onClick={clearFilters}
              className="rounded-full border border-white/10 px-4 py-3 text-sm text-slate-200 transition hover:bg-white/10"
            >
              Limpiar
            </button>
          </div>
        </div>

        <div className="mt-6 flex flex-wrap items-center gap-3 text-sm text-slate-400">
          <span>Filtros activos:</span>
          <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-slate-200">
            {filteredLabel}
          </span>
          <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-slate-200">
            {totalItems} resultados
          </span>
        </div>
      </section>

      <section className="rounded-[2rem] border border-white/10 bg-slate-950/60 p-6 shadow-xl shadow-slate-950/30">
        {loading ? (
          <div className="space-y-3">
            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
              {Array.from({ length: 4 }).map((_, index) => (
                <div key={index} className="h-24 animate-pulse rounded-3xl bg-white/5" />
              ))}
            </div>
            <div className="mt-6 h-80 animate-pulse rounded-3xl bg-white/5" />
          </div>
        ) : error ? (
          <div className="rounded-3xl border border-rose-400/20 bg-rose-400/10 p-5 text-rose-100">
            {error}
          </div>
        ) : detail ? (
          <>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 className="text-xl font-semibold text-white">Transacciones</h3>
                <p className="mt-1 text-sm text-slate-400">
                  Total de resultados: {detail.transactions.totalItems}. Página {displayedPage} de{" "}
                  {displayedTotalPages}.
                </p>
              </div>
              <div className="rounded-full border border-white/10 bg-white/5 px-4 py-2 text-sm text-slate-200">
                {detail.file.status}
              </div>
            </div>

            <div className="mt-6 overflow-hidden rounded-3xl border border-white/10">
              <table className="min-w-full divide-y divide-white/10">
                <thead className="bg-white/5 text-left text-xs uppercase tracking-[0.2em] text-slate-400">
                  <tr>
                    <th className="px-4 py-3">Línea</th>
                    <th className="px-4 py-3">Estado</th>
                    <th className="px-4 py-3">Cuenta</th>
                    <th className="px-4 py-3">Monto</th>
                    <th className="px-4 py-3">Fecha</th>
                    <th className="px-4 py-3">Cuenta original</th>
                    <th className="px-4 py-3">Monto original</th>
                    <th className="px-4 py-3">Fecha original</th>
                    <th className="px-4 py-3">Motivo</th>
                    <th className="px-4 py-3">Reprocesos</th>
                    <th className="px-4 py-3 text-right">Acción</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-white/10 bg-slate-950/40">
                  {currentTransactions.length === 0 ? (
                    <tr>
                      <td colSpan={11} className="px-4 py-10 text-center text-slate-300">
                        No hay transacciones para los filtros seleccionados.
                      </td>
                    </tr>
                  ) : (
                    currentTransactions.map((transaction) => {
                      const canEdit = transaction.status.toUpperCase() === "REJECTED";

                      return (
                        <tr key={transaction.id} className="align-top">
                          <td className="px-4 py-4 text-slate-200">{transaction.lineNumber}</td>
                          <td className="px-4 py-4">
                            <StatusBadge status={transaction.status} />
                          </td>
                          <td className="px-4 py-4 text-slate-200">{transaction.account ?? "-"}</td>
                          <td className="px-4 py-4 text-slate-200">{formatAmount(transaction.amount)}</td>
                          <td className="px-4 py-4 text-slate-300">
                            {formatDateTime(transaction.transactionDate)}
                          </td>
                          <td className="px-4 py-4 text-slate-300">{transaction.rawAccount ?? "-"}</td>
                          <td className="px-4 py-4 text-slate-300">{transaction.rawAmount ?? "-"}</td>
                          <td className="px-4 py-4 text-slate-300">{transaction.rawDate ?? "-"}</td>
                          <td className="px-4 py-4 text-slate-300">
                            {transaction.rejectionReason ?? "-"}
                          </td>
                          <td className="px-4 py-4 text-slate-200">{transaction.reprocessCount}</td>
                          <td className="px-4 py-4 text-right">
                            {canEdit ? (
                              <button
                                type="button"
                                onClick={() => openEditor(transaction)}
                                className="rounded-full bg-cyan-400 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
                              >
                                Corregir monto
                              </button>
                            ) : (
                              <span className="text-sm text-slate-500">No disponible</span>
                            )}
                          </td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            </div>

            <div className="mt-6">
              <Pagination page={displayedPage} totalPages={displayedTotalPages} onPageChange={setPage} />
            </div>
          </>
        ) : null}
      </section>

      {editingTransaction ? (
        <Modal
          title="Corregir monto"
          description={`Actualiza el monto de la transacción de la línea ${editingTransaction.lineNumber}. El backend reprocesará el registro y ajustará los contadores del archivo.`}
          onClose={closeEditor}
          footer={
            <>
              <button
                type="button"
                onClick={closeEditor}
                className="rounded-full border border-white/10 px-4 py-2 text-sm text-slate-200 transition hover:bg-white/10"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void handleSaveAmount()}
                disabled={saving}
                className="rounded-full bg-cyan-400 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {saving ? "Guardando..." : "Guardar cambio"}
              </button>
            </>
          }
        >
          <div className="space-y-4">
            <dl className="grid gap-3 rounded-2xl border border-white/10 bg-slate-950/60 p-4 text-sm text-slate-300 sm:grid-cols-2">
              <div>
                <dt className="text-slate-400">Monto actual</dt>
                <dd className="mt-1 text-slate-100">
                  {formatAmount(editingTransaction.amount ?? Number(editingTransaction.rawAmount))}
                </dd>
              </div>
              <div>
                <dt className="text-slate-400">Monto original</dt>
                <dd className="mt-1 text-slate-100">{editingTransaction.rawAmount ?? "-"}</dd>
              </div>
              <div className="sm:col-span-2">
                <dt className="text-slate-400">Motivo de rechazo</dt>
                <dd className="mt-1 text-slate-100">
                  {editingTransaction.rejectionReason ?? "Sin rechazo"}
                </dd>
              </div>
            </dl>

            <label className="block space-y-2">
              <span className="text-sm text-slate-300">Nuevo monto</span>
              <input
                type="number"
                min="0"
                step="0.01"
                value={newAmount}
                onChange={(event) => setNewAmount(event.target.value)}
                className="w-full rounded-2xl border border-white/10 bg-slate-900 px-4 py-3 text-slate-100 outline-none transition placeholder:text-slate-500 focus:border-cyan-400"
              />
            </label>
          </div>
        </Modal>
      ) : null}

      {successMessage ? (
        <div className="fixed bottom-5 right-5 z-40 max-w-sm rounded-3xl border border-emerald-400/20 bg-emerald-400/15 p-4 text-emerald-50 shadow-2xl shadow-emerald-950/30">
          <p className="font-semibold">Actualización completada</p>
          <p className="mt-1 text-sm">{successMessage}</p>
        </div>
      ) : null}
    </div>
  );
}
