"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { ApiError, getAvailableFiles, getFileHistory, processFile } from "@/services/api";
import type { FileAvailable, FileHistory, ProcessFileResponse } from "@/types/api";
import { formatBytes, formatDateTime } from "@/lib/format";
import { Modal } from "@/components/Modal";
import { StatCard } from "@/components/StatCard";
import { StatusBadge } from "@/components/StatusBadge";

function getDateFromFileName(fileName: string) {
  const match = /^transactions_(\d{2})(\d{2})(\d{4})\.csv$/i.exec(fileName);
  return match ? `${match[1]}/${match[2]}/${match[3]}` : "—";
}

export default function HomePage() {
  const [files, setFiles] = useState<FileAvailable[]>([]);
  const [history, setHistory] = useState<FileHistory[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [selectedFile, setSelectedFile] = useState<FileAvailable | null>(null);
  const [processingFileName, setProcessingFileName] = useState<string | null>(null);
  const [elapsedSeconds, setElapsedSeconds] = useState(0);
  const [result, setResult] = useState<ProcessFileResponse | null>(null);
  const processInFlightRef = useRef(false);

  const loadFiles = useCallback(async () => {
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
  }, []);

  useEffect(() => {
    void loadFiles();
  }, [loadFiles]);

  useEffect(() => {
    const refreshAfterDemoReset = () => void loadFiles();
    window.addEventListener("iroute-demo-reset", refreshAfterDemoReset);
    return () => window.removeEventListener("iroute-demo-reset", refreshAfterDemoReset);
  }, [loadFiles]);

  useEffect(() => {
    if (!processingFileName) {
      setElapsedSeconds(0);
      return;
    }

    const startedAt = Date.now();
    const timer = window.setInterval(() => {
      setElapsedSeconds(Math.floor((Date.now() - startedAt) / 1000));
    }, 1000);

    return () => window.clearInterval(timer);
  }, [processingFileName]);

  const completedFiles = useMemo(
    () => history.filter((file) => file.status === "COMPLETED"),
    [history],
  );

  const handleProcess = async () => {
    if (!selectedFile || processingFileName || processInFlightRef.current) {
      return;
    }

    const fileToProcess = selectedFile;
    processInFlightRef.current = true;
    setProcessingFileName(fileToProcess.fileName);
    setSelectedFile(null);
    setResult(null);
    setError(null);

    try {
      const response = await processFile({ fileName: fileToProcess.fileName });
      setResult(response);
      await loadFiles();
    } catch (err) {
      setError(err instanceof ApiError || err instanceof Error ? err.message : "No se pudo procesar el archivo.");
    } finally {
      processInFlightRef.current = false;
      setProcessingFileName(null);
    }
  };

  const actionsLocked = processingFileName !== null;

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
          <StatCard label="Procesamientos completados" value={loading || error ? "—" : completedFiles.length} hint="Disponibles en historial" />
          <StatCard label="Transacciones procesadas" value={loading || error ? "—" : history.reduce((total, file) => total + file.processedRecords, 0)} hint="Registros aprobados" />
          <StatCard label="Incidencias" value={loading || error ? "—" : history.reduce((total, file) => total + file.rejectedRecords, 0)} hint="Registros rechazados" />
        </div>
      </section>

      {processingFileName ? (
        <section aria-live="polite" className="rounded-xl border border-cyan-400/30 bg-cyan-400/10 p-4 sm:flex sm:items-center sm:justify-between sm:gap-4">
          <div className="flex items-start gap-3">
            <span aria-hidden="true" className="mt-1 h-4 w-4 animate-spin rounded-full border-2 border-cyan-100 border-t-cyan-400" />
            <div>
              <p className="font-semibold text-cyan-50">Procesando {processingFileName}</p>
              <p className="mt-1 text-sm text-cyan-100/80">El archivo está siendo validado y almacenado. Esto puede tardar varios minutos.</p>
            </div>
          </div>
          <p className="mt-3 text-sm font-medium tabular-nums text-cyan-100 sm:mt-0">{elapsedSeconds} s transcurridos</p>
        </section>
      ) : null}

      {result ? (
        <section aria-live="polite" className="rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-4 sm:flex sm:items-center sm:justify-between sm:gap-4">
          <div>
            <p className="font-semibold text-emerald-50">Archivo procesado correctamente</p>
            <p className="mt-1 text-sm text-emerald-100/85">
              {result.fileName}: {result.total} transacciones, {result.processed} procesadas y {result.rejected} rechazadas.
            </p>
          </div>
          <a href={`/files/${result.fileId}`} className="mt-3 inline-flex h-9 items-center rounded-md bg-emerald-300 px-3 text-sm font-semibold text-emerald-950 transition hover:bg-emerald-200 sm:mt-0">
            Ver detalle
          </a>
        </section>
      ) : null}

      {error ? (
        <div role="alert" className="rounded-lg border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-100">
          {error}
        </div>
      ) : null}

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
            disabled={loading || actionsLocked}
            className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800 disabled:cursor-not-allowed disabled:opacity-60"
          >
            Actualizar
          </button>
        </div>

        {loading ? (
          <div className="mt-5 space-y-3" aria-label="Cargando archivos">
            {Array.from({ length: 3 }).map((_, index) => <div key={index} className="h-14 animate-pulse rounded-lg bg-slate-800/70" />)}
          </div>
        ) : files.length === 0 ? (
          <div className="mt-5 rounded-lg border border-dashed border-slate-700 bg-slate-950/30 p-8 text-center text-sm text-slate-300">
            No hay archivos pendientes de procesamiento.
          </div>
        ) : (
          <div className="mt-5 overflow-x-auto rounded-lg border border-slate-800">
            <table className="min-w-[760px] w-full divide-y divide-slate-800 text-left">
              <thead className="bg-slate-900 text-xs uppercase tracking-[0.1em] text-slate-400">
                <tr>
                  <th className="px-4 py-3 font-medium">Archivo</th>
                  <th className="px-4 py-3 font-medium">Fecha del archivo</th>
                  <th className="px-4 py-3 font-medium">Tamaño</th>
                  <th className="px-4 py-3 font-medium">Modificado</th>
                  <th className="px-4 py-3 font-medium">Estado</th>
                  <th className="px-4 py-3 text-right font-medium">Acción</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800 bg-slate-950/30 text-sm">
                {files.map((file) => {
                  const isProcessing = processingFileName === file.fileName;
                  return (
                    <tr key={file.fileName} aria-busy={isProcessing} className="transition hover:bg-slate-800/50">
                      <td className="px-4 py-3 font-medium text-white">{file.fileName}</td>
                      <td className="px-4 py-3 text-slate-300">{getDateFromFileName(file.fileName)}</td>
                      <td className="px-4 py-3 text-slate-300">{formatBytes(file.size)}</td>
                      <td className="px-4 py-3 text-slate-300">{formatDateTime(file.lastModified)}</td>
                      <td className="px-4 py-3"><StatusBadge status="READY" /></td>
                      <td className="px-4 py-3 text-right">
                        <button
                          type="button"
                          onClick={() => setSelectedFile(file)}
                          disabled={actionsLocked}
                          className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60"
                        >
                          {isProcessing ? "Procesando…" : "Procesar"}
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {selectedFile ? (
        <Modal
          title="Confirmar procesamiento"
          description={`Vas a procesar el archivo ${selectedFile.fileName}. Esta acción cargará el CSV y generará su resultado.`}
          onClose={() => setSelectedFile(null)}
          footer={
            <>
              <button type="button" onClick={() => setSelectedFile(null)} className="h-9 rounded-md border border-slate-700 px-3 text-sm text-slate-200 transition hover:bg-slate-800">Cancelar</button>
              <button type="button" onClick={() => void handleProcess()} disabled={actionsLocked} className="h-9 rounded-md bg-cyan-400 px-3 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60">Sí, procesar</button>
            </>
          }
        >
          <dl className="grid gap-3 rounded-lg border border-slate-800 bg-slate-950/60 p-4 text-sm text-slate-300 sm:grid-cols-2">
            <div><dt className="text-slate-400">Archivo</dt><dd className="mt-1 text-slate-100">{selectedFile.fileName}</dd></div>
            <div><dt className="text-slate-400">Fecha del archivo</dt><dd className="mt-1 text-slate-100">{getDateFromFileName(selectedFile.fileName)}</dd></div>
            <div><dt className="text-slate-400">Tamaño</dt><dd className="mt-1 text-slate-100">{formatBytes(selectedFile.size)}</dd></div>
            <div><dt className="text-slate-400">Última modificación</dt><dd className="mt-1 text-slate-100">{formatDateTime(selectedFile.lastModified)}</dd></div>
          </dl>
        </Modal>
      ) : null}
    </div>
  );
}
