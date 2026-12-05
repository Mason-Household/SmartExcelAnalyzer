import { SubmitQueryResponse } from './interfaces/SubmitQueryResponse';
export declare const uploadFile: (file: File) => Promise<string>;
export declare const submitQuery: (query: string, documentId: string) => Promise<SubmitQueryResponse>;
/** One of the user's documents, in the shape the document list shows. */
export interface StoredDocument {
    id: string;
    name: string;
    rowCount: number;
    createdAt: string;
}
/** The signed-in user's documents, newest first. */
export declare const listDocuments: () => Promise<StoredDocument[]>;
/** Deletes one of the signed-in user's documents, rows and all. */
export declare const deleteDocument: (documentId: string) => Promise<void>;
