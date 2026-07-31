export type FileAvailable = {
  fileName: string;
  size: number;
  lastModified: string;
};

export type FileHistory = {
  id: number;
  fileName: string;
  status: string;
  totalRecords: number;
  processedRecords: number;
  rejectedRecords: number;
  startedAt: string;
  finishedAt: string | null;
};

export type FileSummary = {
  id: number;
  fileName: string;
  totalRecords: number;
  processedRecords: number;
  rejectedRecords: number;
  status: string;
};

export type Pagination<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};

export type TransactionRecord = {
  id: number;
  lineNumber: number;
  rawAccount: string | null;
  rawAmount: string | null;
  rawDate: string | null;
  account: string | null;
  amount: number | null;
  transactionDate: string | null;
  status: string;
  rejectionReason: string | null;
  reprocessCount: number;
};

export type FileDetailResponse = {
  file: FileSummary;
  transactions: Pagination<TransactionRecord>;
};

export type ProcessFileRequest = {
  fileName: string;
};

export type ProcessFileResponse = {
  fileId: number;
  fileName: string;
  total: number;
  processed: number;
  rejected: number;
  status: string;
};

export type UpdateAmountRequest = {
  amount: number;
};

export type UpdateAmountResponse = TransactionRecord;

export type DemoResetStatus = {
  isReadyForProcessing: boolean;
  canReset: boolean;
  message: string;
  fileName: string;
  processingId: number | null;
  totalTransactions: number;
  approvedTransactions: number;
  rejectedTransactions: number;
  relatedTransactions: number;
  physicalFileExists: boolean;
  migrationCount: number | null;
};

export type DemoResetResult = {
  message: string;
  processedFiles: number;
  transactions: number;
  csvAvailable: string;
  migrations: string;
  physicalFile: string;
};
