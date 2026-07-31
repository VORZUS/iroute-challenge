import type {
  FileAvailable,
  FileDetailResponse,
  FileHistory,
  DemoResetResult,
  DemoResetStatus,
  ProcessFileRequest,
  ProcessFileResponse,
  UpdateAmountRequest,
  UpdateAmountResponse,
} from "@/types/api";

const API_BASE_URL = (
  process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000"
).replace(/\/$/, "");

type RequestOptions = {
  method?: "GET" | "POST";
  body?: unknown;
};

class ApiError extends Error {
  status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = "ApiError";
    this.status = status;
  }
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: options.method ?? "GET",
    headers: {
      "Content-Type": "application/json",
    },
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });

  if (!response.ok) {
    const text = await response.text();
    let message = text || "Ocurrió un error al consultar el backend.";

    try {
      const json = JSON.parse(text) as { message?: string; title?: string; error?: string };
      message = json.message ?? json.title ?? json.error ?? message;
    } catch {
      // Keep fallback text.
    }

    throw new ApiError(message, response.status);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export async function getAvailableFiles() {
  return request<FileAvailable[]>("/files/available");
}

export async function getFileHistory() {
  return request<FileHistory[]>("/files");
}

export async function getFileDetail(
  fileId: number,
  params: { page?: number; pageSize?: number; status?: string; account?: string; sortBy?: string; sortDirection?: "asc" | "desc" } = {},
) {
  const searchParams = new URLSearchParams();

  if (params.page !== undefined) {
    searchParams.set("page", String(params.page));
  }

  if (params.pageSize !== undefined) {
    searchParams.set("pageSize", String(params.pageSize));
  }

  if (params.status) {
    searchParams.set("status", params.status);
  }

  if (params.account) {
    searchParams.set("account", params.account);
  }

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy);
  }

  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection);
  }

  const suffix = searchParams.toString() ? `?${searchParams.toString()}` : "";
  return request<FileDetailResponse>(`/files/${fileId}${suffix}`);
}

export async function processFile(requestBody: ProcessFileRequest) {
  return request<ProcessFileResponse>("/files/process", {
    method: "POST",
    body: requestBody,
  });
}

export async function updateTransactionAmount(
  transactionId: number,
  requestBody: UpdateAmountRequest,
) {
  return request<UpdateAmountResponse>(`/transactions/${transactionId}`, {
    method: "POST",
    body: requestBody,
  });
}

export async function getDemoResetStatus() {
  return request<DemoResetStatus>("/internal/demo/status");
}

export async function resetDemo() {
  return request<DemoResetResult>("/internal/demo/reset", {
    method: "POST",
  });
}

export { ApiError, API_BASE_URL };
