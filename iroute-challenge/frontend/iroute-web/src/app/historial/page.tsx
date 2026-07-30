"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { getFileHistory } from "@/services/api";
import type { FileHistory } from "@/types/api";
import { formatDateTime } from "@/lib/format";
import { StatCard } from "@/components/StatCard";
import { StatusBadge } from "@/components/StatusBadge";

export default function HistoryPage() {
  const [files, setFiles] = useState<FileHistory[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadHistory = async () => {
    setLoading(true);
    setError(null);

    try {
      setFiles(await getFileHistory());
    } catch (err) {
      setError(err instanceof Error ? err.message : "No se pudo cargar el historial.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadHistory();
  }, []);

  const totalFiles = files.length;
  const totalProcessed = files.reduce((acc, file) => acc + file.processedRecords, 0);
  const totalRejected = files.reduce((acc, file) => acc + file.rejectedRecords, 0);

  return (
    <div className="space-y-8">
      <section className="rounded-[2rem] border border-white/10 bg-white/5 p-8 shadow-2xl shadow-slate-950/40">
        <div className="space-y-4">
          <div className="inline-flex rounded-full border border-cyan-400/20 bg-cyan-400/10 px-4 py-1 text-xs font-semibold uppercase tracking-[0.3em] text-cyan-200">
            Historial
          </div>
          <h2 className="text-4xl font-semibold tracking-tight text-white">
            Revisa el estado de cada archivo ya procesado.
          </h2>
          <p className="max-w-3xl text-base leading-7 text-slate-300">
            Aquí se consulta <code className="rounded bg-white/10 px-1.5 py-0.5">GET /files</code>,
            mostrando archivo, estado, totales, procesadas, rechazadas y fecha de inicio.
          </p>
        </div>

        <div className="mt-6 grid gap-4 md:grid-cols-3">
          <StatCard label="Archivos" value={totalFiles} hint="Procesados o en curso" />
          <StatCard label="Procesadas" value={totalProcessed} hint="Suma de todas las filas aprobadas" />
          <StatCard label="Rechazadas" value={totalRejected} hint="Suma de todas las filas no válidas" />
        </div>
      </section>

      <section className="rounded-[2rem] border border-white/10 bg-slate-950/60 p-6 shadow-xl shadow-slate-950/30">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h3 className="text-xl font-semibold text-white">Archivos procesados</h3>
            <p className="mt-1 text-sm text-slate-400">
              Cada fila permite abrir el detalle con sus transacciones paginadas.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void loadHistory()}
            className="rounded-full border border-white/10 px-4 py-2 text-sm text-slate-200 transition hover:bg-white/10"
          >
            Recargar
          </button>
        </div>

        {loading ? (
          <div className="mt-6 space-y-3">
            {Array.from({ length: 4 }).map((_, index) => (
              <div key={index} className="h-20 animate-pulse rounded-2xl bg-white/5" />
            ))}
          </div>
        ) : error ? (
          <div className="mt-6 rounded-3xl border border-rose-400/20 bg-rose-400/10 p-5 text-rose-100">
            {error}
          </div>
        ) : files.length === 0 ? (
          <div className="mt-6 rounded-3xl border border-dashed border-white/15 bg-white/5 p-8 text-center text-slate-300">
            No hay archivos procesados todavía.
          </div>
        ) : (
          <div className="mt-6 overflow-hidden rounded-3xl border border-white/10">
            <table className="min-w-full divide-y divide-white/10">
              <thead className="bg-white/5 text-left text-xs uppercase tracking-[0.2em] text-slate-400">
                <tr>
                  <th className="px-4 py-3">Archivo</th>
                  <th className="px-4 py-3">Estado</th>
                  <th className="px-4 py-3">Total</th>
                  <th className="px-4 py-3">Procesadas</th>
                  <th className="px-4 py-3">Rechazadas</th>
                  <th className="px-4 py-3">Fecha</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/10 bg-slate-950/40">
                {files.map((file) => (
                  <tr key={file.id} className="align-top">
                    <td className="px-4 py-4">
                      <p className="font-medium text-white">{file.fileName}</p>
                      <p className="mt-1 text-sm text-slate-400">ID {file.id}</p>
                    </td>
                    <td className="px-4 py-4">
                      <StatusBadge status={file.status} />
                    </td>
                    <td className="px-4 py-4 text-slate-200">{file.totalRecords}</td>
                    <td className="px-4 py-4 text-slate-200">{file.processedRecords}</td>
                    <td className="px-4 py-4 text-slate-200">{file.rejectedRecords}</td>
                    <td className="px-4 py-4 text-slate-300">
                      <p>{formatDateTime(file.startedAt)}</p>
                      <p className="mt-1 text-xs text-slate-500">
                        {file.finishedAt ? `Finalizado: ${formatDateTime(file.finishedAt)}` : "Sin cierre"}
                      </p>
                    </td>
                    <td className="px-4 py-4 text-right">
                      <Link
                        href={`/files/${file.id}`}
                        className="inline-flex rounded-full bg-cyan-400 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
                      >
                        Ver detalle
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
