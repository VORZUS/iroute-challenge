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
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [status, setStatus] = useState("");
  const [sortBy, setSortBy] = useState("id");
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("asc");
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

    const isInitialLoad = detail === null;
    if (isInitialLoad) {
      setLoading(true);
    } else {
      setRefreshing(true);
    }
    setError(null);

    try {
      const response = await getFileDetail(fileId, {
        page,
        pageSize,
        status: status || undefined,
        account: appliedAccount || undefined,
        sortBy,
        sortDirection,
      });
      setDetail(response);
    } catch (err) {
      setError(err instanceof Error ? err.message : "No fue posible cargar el detalle.");
      setDetail(null);
    } finally {
      if (isInitialLoad) {
        setLoading(false);
      } else {
        setRefreshing(false);
      }
    }
  };

  useEffect(() => {
    void loadDetail();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [fileId, page, pageSize, status, appliedAccount, sortBy, sortDirection]);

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

  const displayedPage = refreshing ? page : (detail?.transactions.page ?? page);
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

  const handleSort = (nextSortBy: string) => {
    setPage(1);
    if (sortBy === nextSortBy) {
      setSortDirection((currentDirection) => currentDirection === "asc" ? "desc" : "asc");
      return;
    }

    setSortBy(nextSortBy);
    setSortDirection("asc");
  };

  const sortLabel = (field: string, label: string) => (
    <button
      type="button"
      onClick={() => handleSort(field)}
      className="inline-flex items-center gap-1 text-left font-medium transition hover:text-cyan-200 focus:outline-none focus-visible:text-cyan-200"
      aria-label={`Ordenar por ${label}`}
    >
      {label}
      <span aria-hidden="true" className={sortBy === field ? "text-cyan-300" : "text-slate-600"}>
        {sortBy === field ? (sortDirection === "asc" ? "↑" : "↓") : "↕"}
      </span>
    </button>
  );

  const canCorrectAmount = (transaction: TransactionRecord) => {
    const reason = transaction.rejectionReason?.toLocaleLowerCase() ?? "";
    return transaction.status.toUpperCase() === "REJECTED" && reason.includes("monto");
  };

  return (
    <div className="space-y-5">
      <section className="border-b border-slate-800 pb-5">
        <p className="truncate text-xs text-slate-500">
          Procesamientos <span className="px-1 text-slate-700">/</span>{" "}
          {detail?.file.fileName ?? `Archivo ${Number.isFinite(fileId) ? `#${fileId}` : ""}`}
        </p>
        <h2 className="mt-2 text-2xl font-semibold tracking-tight text-white sm:text-[28px]">
          Detalle del procesamiento
        </h2>
        <p className="mt-1 text-sm text-slate-400">
          Consulta, filtra y gestiona las incidencias del archivo.
        </p>

        <div className="mt-5 grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <StatCard
            label="Estado"
            value={detail ? formatStatus(detail.file.status) : "Cargando"}
            hint="Estado actual del archivo"
          />
          <StatCard
            label="Total"
            value={detail ? detail.file.totalRecords : "—"}
            hint={`Mostrando ${filteredLabel}`}
          />
          <StatCard
            label="Procesadas"
            value={detail ? detail.file.processedRecords : "—"}
            hint="Registros aprobados"
          />
          <StatCard
            label="Rechazadas"
            value={detail ? detail.file.rejectedRecords : "—"}
            hint="Incidencias por revisar"
          />
        </div>
      </section>

      <section className="rounded-xl border border-slate-800 bg-slate-900/40 p-4 sm:p-5">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div>
            <h3 className="text-lg font-semibold text-white">Filtros</h3>
            <p className="mt-1 text-sm text-slate-400">
              Ajusta la vista por estado, cuenta o cantidad de registros.
            </p>
          </div>

          <button
            type="button"
            onClick={() => void loadDetail()}
            disabled={loading || refreshing}
            className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800 disabled:cursor-not-allowed disabled:opacity-60"
          >
            Recargar
          </button>
        </div>

        <div className="mt-4 grid gap-3 lg:grid-cols-[0.8fr_1fr_0.8fr_auto] lg:items-end">
          <label className="space-y-2">
            <span className="text-sm text-slate-300">Estado</span>
            <select
              value={status}
              onChange={(event) => {
                setPage(1);
                setStatus(event.target.value);
              }}
              className="h-10 w-full rounded-md border border-slate-700 bg-slate-950 px-3 text-sm text-slate-100 outline-none transition focus:border-cyan-400"
            >
              <option value="">Todos</option>
              <option value="PROCESSED">Procesadas</option>
              <option value="REJECTED">Rechazadas</option>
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
              className="h-10 w-full rounded-md border border-slate-700 bg-slate-950 px-3 text-sm text-slate-100 outline-none transition placeholder:text-slate-500 focus:border-cyan-400"
            />
          </label>

          <label className="space-y-2">
            <span className="text-sm text-slate-300">Registros por página</span>
            <select
              value={pageSize}
              onChange={(event) => {
                setPage(1);
                setPageSize(Number(event.target.value));
              }}
              className="h-10 w-full rounded-md border border-slate-700 bg-slate-950 px-3 text-sm text-slate-100 outline-none transition focus:border-cyan-400"
            >
              <option value={10}>10</option>
              <option value={20}>20</option>
              <option value={50}>50</option>
              <option value={100}>100</option>
            </select>
          </label>

          <div className="flex flex-wrap gap-3 lg:justify-end">
            <button
              type="button"
              onClick={applyAccountFilter}
              className="h-10 rounded-md bg-cyan-400 px-4 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
            >
              Buscar
            </button>
            <button
              type="button"
              onClick={clearFilters}
              className="h-10 rounded-md border border-slate-700 px-4 text-sm text-slate-200 transition hover:bg-slate-800"
            >
              Limpiar
            </button>
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center gap-2 text-sm text-slate-400">
          <span>Vista actual:</span>
          <span className="rounded-md border border-slate-700 bg-slate-950/60 px-3 py-1 text-slate-200">
            {filteredLabel}
          </span>
          <span className="rounded-md border border-slate-700 bg-slate-950/60 px-3 py-1 text-slate-200">
            {totalItems} resultados
          </span>
        </div>
      </section>

      <section className="rounded-xl border border-slate-800 bg-slate-900/40 p-4 sm:p-5">
        {loading ? (
          <div className="space-y-3">
            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
              {Array.from({ length: 4 }).map((_, index) => (
                <div key={index} className="h-20 animate-pulse rounded-lg bg-slate-800/70" />
              ))}
            </div>
            <div className="mt-5 h-80 animate-pulse rounded-lg bg-slate-800/70" />
          </div>
        ) : error ? (
          <div className="rounded-lg border border-rose-400/20 bg-rose-400/10 p-4 text-sm text-rose-100">
            {error}
          </div>
        ) : detail ? (
          <>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 className="text-lg font-semibold text-white">Transacciones</h3>
                <p className="mt-1 text-sm text-slate-400">
                  Total de resultados: {detail.transactions.totalItems}. Página {displayedPage} de{" "}
                  {displayedTotalPages}.
                </p>
              </div>
              <div className="rounded-md border border-slate-700 bg-slate-950/60 px-3 py-1.5 text-sm text-slate-200">
                {refreshing ? "Actualizando página…" : formatStatus(detail.file.status)}
              </div>
            </div>

            <div className="mt-5 overflow-x-auto rounded-lg border border-slate-800">
              <table className="min-w-[1150px] w-full divide-y divide-slate-800 text-sm">
                <thead className="bg-slate-900 text-left text-xs uppercase tracking-[0.1em] text-slate-400">
                  <tr>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("id", "Línea")}</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("status", "Estado")}</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("account", "Cuenta")}</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("amount", "Monto")}</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("date", "Fecha")}</th>
                    <th colSpan={3} className="border-x border-slate-800 px-4 py-2 text-center font-medium">Datos recibidos</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3 font-medium">Motivo</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3">{sortLabel("reprocessCount", "Reprocesos")}</th>
                    <th rowSpan={2} className="whitespace-nowrap px-4 py-3 text-right font-medium">Acción</th>
                  </tr>
                  <tr>
                    <th className="whitespace-nowrap border-l border-slate-800 px-4 py-2 font-medium">Cuenta</th>
                    <th className="whitespace-nowrap px-4 py-2 font-medium">Monto</th>
                    <th className="whitespace-nowrap border-r border-slate-800 px-4 py-2 font-medium">Fecha</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800 bg-slate-950/30">
                  {currentTransactions.length === 0 ? (
                    <tr>
                      <td colSpan={11} className="px-4 py-10 text-center text-slate-300">
                        No hay transacciones para los filtros seleccionados.
                      </td>
                    </tr>
                  ) : (
                    currentTransactions.map((transaction) => {
                      const isRejected = transaction.status.toUpperCase() === "REJECTED";
                      const canEdit = canCorrectAmount(transaction);

                      return (
                        <tr key={transaction.id} className="align-top transition hover:bg-slate-800/50">
                          <td className="whitespace-nowrap px-4 py-3 text-slate-200">{transaction.lineNumber}</td>
                          <td className="whitespace-nowrap px-4 py-3">
                            <StatusBadge status={transaction.status} />
                          </td>
                          <td className="whitespace-nowrap px-4 py-3 text-slate-200">{transaction.account ?? "-"}</td>
                          <td className="whitespace-nowrap px-4 py-3 text-slate-200">{formatAmount(transaction.amount)}</td>
                          <td className="whitespace-nowrap px-4 py-3 text-slate-300">
                            {formatDateTime(transaction.transactionDate)}
                          </td>
                          <td className="whitespace-nowrap border-l border-slate-800 px-4 py-3 text-slate-300">{transaction.rawAccount ?? "-"}</td>
                          <td className="whitespace-nowrap px-4 py-3 text-slate-300">{transaction.rawAmount ?? "-"}</td>
                          <td className="whitespace-nowrap border-r border-slate-800 px-4 py-3 text-slate-300">{transaction.rawDate ?? "-"}</td>
                          <td className="max-w-72 px-4 py-3 text-slate-300">{transaction.rejectionReason ?? "-"}</td>
                          <td className="whitespace-nowrap px-4 py-3 text-slate-200">{transaction.reprocessCount}</td>
                          <td className="whitespace-nowrap px-4 py-3 text-right">
                            {canEdit ? (
                              <button
                                type="button"
                                onClick={() => openEditor(transaction)}
                                className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
                              >
                                Corregir monto
                              </button>
                            ) : isRejected ? (
                              <span
                                title="Esta versión solo permite corregir el monto."
                                className="inline-flex cursor-help text-xs text-slate-500"
                              >
                                Corrección no disponible
                              </span>
                            ) : (
                              <span className="text-sm text-slate-500">—</span>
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
              <Pagination
                page={displayedPage}
                totalPages={displayedTotalPages}
                onPageChange={setPage}
                disabled={refreshing}
              />
            </div>
          </>
        ) : null}
      </section>

      {editingTransaction ? (
        <Modal
          title="Corregir monto"
          description="Ingresa el monto corregido para volver a validar esta transacción."
          onClose={closeEditor}
          footer={
            <>
              <button
                type="button"
                onClick={closeEditor}
                className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void handleSaveAmount()}
                disabled={saving}
                className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {saving ? "Guardando..." : "Guardar cambio"}
              </button>
            </>
          }
        >
          <div className="space-y-4">
            <dl className="grid gap-3 rounded-lg border border-slate-800 bg-slate-950/60 p-4 text-sm text-slate-300 sm:grid-cols-2">
              <div>
                <dt className="text-slate-400">Línea</dt>
                <dd className="mt-1 text-slate-100">{editingTransaction.lineNumber}</dd>
              </div>
              <div>
                <dt className="text-slate-400">Monto recibido</dt>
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
