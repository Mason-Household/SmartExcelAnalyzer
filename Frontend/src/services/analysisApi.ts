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