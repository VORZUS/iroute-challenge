"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { ApiError, getAvailableFiles, processFile } from "@/services/api";
import type { FileAvailable, ProcessFileResponse } from "@/types/api";
import { formatBytes, formatDateTime } from "@/lib/format";
import { Modal } from "@/components/Modal";
import { StatCard } from "@/components/StatCard";
import { StatusBadge } from "@/components/StatusBadge";

export default function HomePage() {
  const router = useRouter();
  const [files, setFiles] = useState<FileAvailable[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [selectedFile, setSelectedFile] = useState<FileAvailable | null>(null);
  const [processing, setProcessing] = useState(false);
  const [result, setResult] = useState<ProcessFileResponse | null>(null);

  const loadFiles = async () => {
    setLoading(true);
    setError(null);

    try {
      const response = await getAvailableFiles();
      setFiles(response);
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
    <div className="space-y-8">
      <section className="overflow-hidden rounded-[2rem] border border-white/10 bg-white/5 p-8 shadow-2xl shadow-slate-950/40">
        <div className="grid gap-6 lg:grid-cols-[1.5fr_0.8fr] lg:items-end">
          <div className="space-y-4">
            <div className="inline-flex rounded-full border border-cyan-400/20 bg-cyan-400/10 px-4 py-1 text-xs font-semibold uppercase tracking-[0.3em] text-cyan-200">
              Archivos disponibles
            </div>
            <h2 className="max-w-3xl text-4xl font-semibold tracking-tight text-white sm:text-5xl">
              Selecciona el CSV pendiente, procésalo y ve directo a su detalle.
            </h2>
            <p className="max-w-2xl text-base leading-7 text-slate-300">
              El frontend consulta el backend en tiempo real, muestra tamaño y fecha del
              archivo, y confirma la acción antes de llamar a la API de procesamiento.
            </p>
          </div>

          <div className="grid gap-4 sm:grid-cols-3 lg:grid-cols-1">
            <StatCard
              label="Backend"
              value="Conectado"
              hint="Consumo centralizado en src/services/api.ts"
            />
            <StatCard
              label="Archivos pendientes"
              value={files.length}
              hint="Solo CSV no procesados"
            />
            <div className="rounded-3xl border border-emerald-400/20 bg-emerald-400/10 p-5">
              <StatusBadge status="READY" />
              <p className="mt-3 text-sm leading-6 text-emerald-50/90">
                La pantalla usa textos en español, carga progresiva y confirmación previa
                al procesamiento.
              </p>
            </div>
          </div>
        </div>
      </section>

      <section className="rounded-[2rem] border border-white/10 bg-slate-950/60 p-6 shadow-xl shadow-slate-950/30">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h3 className="text-xl font-semibold text-white">Listado</h3>
            <p className="mt-1 text-sm text-slate-400">
              Nombre, tamaño y fecha de modificación de cada CSV disponible.
            </p>
          </div>
          <button
            type="button"
            onClick={() => void loadFiles()}
            className="rounded-full border border-white/10 px-4 py-2 text-sm text-slate-200 transition hover:bg-white/10"
          >
            Recargar
          </button>
        </div>

        {loading ? (
          <div className="mt-6 grid gap-4 md:grid-cols-2 xl:grid-cols-3">
            {Array.from({ length: 3 }).map((_, index) => (
              <div key={index} className="h-44 animate-pulse rounded-3xl bg-white/5" />
            ))}
          </div>
        ) : error ? (
          <div className="mt-6 rounded-3xl border border-rose-400/20 bg-rose-400/10 p-5 text-rose-100">
            {error}
          </div>
        ) : files.length === 0 ? (
          <div className="mt-6 rounded-3xl border border-dashed border-white/15 bg-white/5 p-8 text-center text-slate-300">
            No hay archivos CSV disponibles en este momento.
          </div>
        ) : (
          <div className="mt-6 grid gap-4 md:grid-cols-2 xl:grid-cols-3">
            {files.map((file) => (
              <article
                key={file.fileName}
                className="rounded-3xl border border-white/10 bg-white/5 p-5 transition hover:-translate-y-0.5 hover:border-cyan-400/30 hover:bg-white/10"
              >
                <div className="flex items-start justify-between gap-4">
                  <div>
                    <p className="text-lg font-semibold text-white">{file.fileName}</p>
                    <p className="mt-2 text-sm text-slate-400">
                      Tamaño: <span className="text-slate-200">{formatBytes(file.size)}</span>
                    </p>
                    <p className="mt-1 text-sm text-slate-400">
                      Fecha:{" "}
                      <span className="text-slate-200">{formatDateTime(file.lastModified)}</span>
                    </p>
                  </div>
                </div>

                <div className="mt-5 flex items-center justify-between gap-3">
                  <span className="rounded-full border border-slate-700 bg-slate-900 px-3 py-1 text-xs font-medium uppercase tracking-[0.2em] text-slate-200">
                    Pendiente
                  </span>
                  <button
                    type="button"
                    onClick={() => setSelectedFile(file)}
                    className="rounded-full bg-cyan-400 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300"
                  >
                    Procesar
                  </button>
                </div>
              </article>
            ))}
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
                className="rounded-full border border-white/10 px-4 py-2 text-sm text-slate-200 transition hover:bg-white/10"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void handleProcess()}
                disabled={processing}
                className="rounded-full bg-cyan-400 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {processing ? "Procesando..." : "Sí, procesar"}
              </button>
            </>
          }
        >
          <dl className="grid gap-3 rounded-2xl border border-white/10 bg-slate-950/60 p-4 text-sm text-slate-300 sm:grid-cols-2">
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
        <div className="fixed bottom-5 right-5 z-40 max-w-sm rounded-3xl border border-emerald-400/20 bg-emerald-400/15 p-4 text-emerald-50 shadow-2xl shadow-emerald-950/30">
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
