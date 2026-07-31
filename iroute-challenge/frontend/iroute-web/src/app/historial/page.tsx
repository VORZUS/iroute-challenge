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
    <div className="space-y-5">
      <section className="border-b border-slate-800 pb-5">
        <h2 className="text-2xl font-semibold tracking-tight text-white sm:text-[28px]">
          Procesamientos
        </h2>
        <p className="mt-1 text-sm text-slate-400">
          Consulta el resultado de los archivos procesados.
        </p>

        <div className="mt-5 grid gap-3 md:grid-cols-3">
          <StatCard label="Archivos procesados" value={totalFiles} hint="Procesados o en curso" />
          <StatCard label="Transacciones aprobadas" value={totalProcessed} hint="Registros procesados" />
          <StatCard label="Incidencias" value={totalRejected} hint="Registros rechazados" />
        </div>
      </section>

      <section className="rounded-xl border border-slate-800 bg-slate-900/40 p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h3 className="text-lg font-semibold text-white">Archivos procesados</h3>
            <p className="mt-1 text-sm text-slate-400">
              Revisa el estado y el resultado de cada procesamiento.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void loadHistory()}
            className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800"
          >
            Recargar
          </button>
        </div>

        {loading ? (
          <div className="mt-5 space-y-3">
            {Array.from({ length: 4 }).map((_, index) => (
              <div key={index} className="h-14 animate-pulse rounded-lg bg-slate-800/70" />
            ))}
          </div>
        ) : error ? (
          <div className="mt-5 rounded-lg border border-rose-400/20 bg-rose-400/10 p-4 text-sm text-rose-100">
            {error}
          </div>
        ) : files.length === 0 ? (
          <div className="mt-5 rounded-lg border border-dashed border-slate-700 bg-slate-950/30 p-8 text-center text-sm text-slate-300">
            No hay archivos procesados todavía.
          </div>
        ) : (
          <div className="mt-5 overflow-x-auto rounded-lg border border-slate-800">
            <table className="min-w-[900px] w-full divide-y divide-slate-800">
              <thead className="bg-slate-900 text-left text-xs uppercase tracking-[0.1em] text-slate-400">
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
              <tbody className="divide-y divide-slate-800 bg-slate-950/30 text-sm">
                {files.map((file) => (
                  <tr key={file.id} className="align-top transition hover:bg-slate-800/50">
                    <td className="px-4 py-3">
                      <p className="font-medium text-white">{file.fileName}</p>
                      <p className="mt-0.5 text-xs text-slate-500">ID {file.id}</p>
                    </td>
                    <td className="px-4 py-3">
                      <StatusBadge status={file.status} />
                    </td>
                    <td className="px-4 py-3 text-slate-200">{file.totalRecords}</td>
                    <td className="px-4 py-3 text-slate-200">{file.processedRecords}</td>
                    <td className="px-4 py-3 text-slate-200">{file.rejectedRecords}</td>
                    <td className="px-4 py-3 text-slate-300">
                      <p>{formatDateTime(file.startedAt)}</p>
                      <p className="mt-0.5 text-xs text-slate-500">
                        {file.finishedAt ? `Finalizado: ${formatDateTime(file.finishedAt)}` : "Sin cierre"}
                      </p>
                    </td>
                    <td className="px-4 py-3 text-right">
                      <Link
                        href={`/files/${file.id}`}
                        className="inline-flex h-9 items-center rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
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
