import axiosInstance from './axiosInstance';
import { SubmitQueryResponse } from './interfaces/SubmitQueryResponse';

export const uploadFile = async (file: File): Promise<string> => {
  const formData = new FormData();
  formData.append('fileToUpload', file);

  try {
    const response = await axiosInstance.post('/analysis/upload', formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
      },
      // Computing embeddings for a large sheet can take minutes. The backend stops
      // processing when the request is aborted, so don't apply the default 30s timeout.
      timeout: 0,
    });

    return response.data.documentId;
  } catch (error) {
    console.error('File upload error:', error);
    throw error;
  }
}

export const submitQuery = async (
  query: string, 
  documentId: string
): Promise<SubmitQueryResponse> => {
  // The first question after a start loads the answer model onto the GPU,
  // which can take longer than the default 30 seconds.
  const response = await axiosInstance.post<SubmitQueryResponse>('/analysis/query', {
    query,
    documentId,
  }, { timeout: 300000 });
  return response.data;
};

interface DocumentSummaryResponse {
  id: string;
  fileName: string;
  rowCount: number;
  createdAt: string;
}

/** One of the user's documents, in the shape the document list shows. */
export interface StoredDocument {
  id: string;
  name: string;
  rowCount: number;
  createdAt: string;
}

/** The signed-in user's documents, newest first. */
export const listDocuments = async (): Promise<StoredDocument[]> => {
  const response = await axiosInstance.get<DocumentSummaryResponse[]>('/analysis/documents');
  return response.data.map((d) => ({
    id: d.id,
    name: d.fileName,
    rowCount: d.rowCount,
    createdAt: d.createdAt,
  }));
};

/** Deletes one of the signed-in user's documents, rows and all. */
export const deleteDocument = async (documentId: string): Promise<void> => {
  await axiosInstance.delete(`/analysis/documents/${encodeURIComponent(documentId)}`);
};
