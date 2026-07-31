"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { ApiError, getAvailableFiles, getFileHistory, processFile } from "@/services/api";
import type { FileAvailable, FileHistory, ProcessFileResponse } from "@/types/api";
import { formatBytes, formatDateTime } from "@/lib/format";
import { Modal } from "@/components/Modal";
import { StatCard } from "@/components/StatCard";
import { StatusBadge } from "@/components/StatusBadge";

export default function HomePage() {
  const router = useRouter();
  const [files, setFiles] = useState<FileAvailable[]>([]);
  const [history, setHistory] = useState<FileHistory[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [selectedFile, setSelectedFile] = useState<FileAvailable | null>(null);
  const [processing, setProcessing] = useState(false);
  const [result, setResult] = useState<ProcessFileResponse | null>(null);

  const loadFiles = async () => {
    setLoading(true);
    setError(null);

    try {
      const [availableFiles, processedFiles] = await Promise.all([getAvailableFiles(), getFileHistory()]);
      setFiles(availableFiles);
      setHistory(processedFiles);
    } catch (err) {
      setError(err instanceof Error ? err.message : "No fue posible cargar los archivos.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadFiles();
  }, []);

  const handleProcess = async () => {
    if (!selectedFile) {
      return;
    }

    setProcessing(true);
    setError(null);

    try {
      const response = await processFile({ fileName: selectedFile.fileName });
      setResult(response);
      setSelectedFile(null);
      router.push(`/files/${response.fileId}`);
    } catch (err) {
      setError(err instanceof ApiError || err instanceof Error ? err.message : "No se pudo procesar el archivo.");
    } finally {
      setProcessing(false);
    }
  };

  return (
    <div className="space-y-5">
      <section className="border-b border-slate-800 pb-5">
        <h2 className="text-2xl font-semibold tracking-tight text-white sm:text-[28px]">
          Centro de operaciones de transacciones
        </h2>
        <p className="mt-1 text-sm text-slate-400">
          Consulta y procesa los archivos bancarios disponibles en el directorio configurado.
        </p>

        <div className="mt-5 grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <StatCard label="Archivos disponibles" value={loading || error ? "—" : files.length} hint="Detectados en /input" />
          <StatCard label="Procesamientos completados" value={loading || error ? "—" : history.filter((file) => file.status === "COMPLETED").length} hint="Disponibles en historial" />
          <StatCard
            label="Transacciones procesadas"
            value={loading || error ? "—" : history.reduce((total, file) => total + file.processedRecords, 0)}
            hint="Registros aprobados"
          />
          <StatCard label="Incidencias" value={loading || error ? "—" : history.reduce((total, file) => total + file.rejectedRecords, 0)} hint="Registros rechazados" />
        </div>
      </section>

      <section className="rounded-xl border border-slate-800 bg-slate-900/40 p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h3 className="text-lg font-semibold text-white">Archivos disponibles en /input</h3>
            <p className="mt-1 text-sm text-slate-400">
              El directorio configurado se consulta directamente. Ningún archivo se procesa automáticamente.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void loadFiles()}
            className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800"
          >
            Actualizar
          </button>
        </div>

        {loading ? (
          <div className="mt-5 space-y-3">
            {Array.from({ length: 3 }).map((_, index) => (
              <div key={index} className="h-14 animate-pulse rounded-lg bg-slate-800/70" />
            ))}
          </div>
        ) : error ? (
          <div className="mt-5 rounded-lg border border-rose-400/20 bg-rose-400/10 p-4 text-sm text-rose-100">
            {error}
          </div>
        ) : files.length === 0 ? (
          <div className="mt-5 rounded-lg border border-dashed border-slate-700 bg-slate-950/30 p-8 text-center text-sm text-slate-300">
            No hay archivos pendientes de procesamiento.
          </div>
        ) : (
          <div className="mt-5 overflow-x-auto rounded-lg border border-slate-800">
            <table className="min-w-[680px] w-full divide-y divide-slate-800 text-left">
              <thead className="bg-slate-900 text-xs uppercase tracking-[0.1em] text-slate-400">
                <tr>
                  <th className="px-4 py-3 font-medium">Archivo</th>
                  <th className="px-4 py-3 font-medium">Tamaño</th>
                  <th className="px-4 py-3 font-medium">Recibido</th>
                  <th className="px-4 py-3 font-medium">Estado</th>
                  <th className="px-4 py-3 text-right font-medium">Acción</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800 bg-slate-950/30 text-sm">
                {files.map((file) => (
                  <tr key={file.fileName} className="transition hover:bg-slate-800/50">
                    <td className="px-4 py-3 font-medium text-white">{file.fileName}</td>
                    <td className="px-4 py-3 text-slate-300">{formatBytes(file.size)}</td>
                    <td className="px-4 py-3 text-slate-300">{formatDateTime(file.lastModified)}</td>
                    <td className="px-4 py-3"><StatusBadge status="READY" /></td>
                    <td className="px-4 py-3 text-right">
                      <button
                        type="button"
                        onClick={() => setSelectedFile(file)}
                        className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
                      >
                        Procesar
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {selectedFile ? (
        <Modal
          title="Confirmar procesamiento"
          description={`Vas a procesar el archivo ${selectedFile.fileName}. Esta acción cargará el CSV y redirigirá al detalle del archivo.`}
          onClose={() => setSelectedFile(null)}
          footer={
            <>
              <button
                type="button"
                onClick={() => setSelectedFile(null)}
                className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void handleProcess()}
                disabled={processing}
                className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {processing ? "Procesando..." : "Sí, procesar"}
              </button>
            </>
          }
        >
          <dl className="grid gap-3 rounded-lg border border-slate-800 bg-slate-950/60 p-4 text-sm text-slate-300 sm:grid-cols-2">
            <div>
              <dt className="text-slate-400">Archivo</dt>
              <dd className="mt-1 text-slate-100">{selectedFile.fileName}</dd>
            </div>
            <div>
              <dt className="text-slate-400">Tamaño</dt>
              <dd className="mt-1 text-slate-100">{formatBytes(selectedFile.size)}</dd>
            </div>
            <div className="sm:col-span-2">
              <dt className="text-slate-400">Última modificación</dt>
              <dd className="mt-1 text-slate-100">{formatDateTime(selectedFile.lastModified)}</dd>
            </div>
          </dl>
        </Modal>
      ) : null}

      {result ? (
        <div className="fixed bottom-5 right-5 z-40 max-w-sm rounded-lg border border-emerald-400/20 bg-emerald-400/15 p-4 text-emerald-50 shadow-xl shadow-emerald-950/30">
          <p className="font-semibold">Archivo procesado</p>
          <p className="mt-1 text-sm">
            {result.fileName} fue procesado con {result.processed} transacciones
            aprobadas y {result.rejected} rechazadas.
          </p>
        </div>
      ) : null}
    </div>
  );
}
