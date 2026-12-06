import React from 'react';
import '@testing-library/jest-dom';
import { render, screen, fireEvent } from '@testing-library/react';
import DocumentList from './DocumentList';
import { describe, expect, it, jest } from '@jest/globals';

const mockDocuments = [
  { id: '1', name: 'Document 1' },
  { id: '2', name: 'Document 2' },
];

describe('DocumentList', () => {
  it('renders the document list', () => {
    render(<DocumentList documents={mockDocuments} selectedDocument={null} onSelectDocument={jest.fn()} />);
    expect(screen.getByText(/Document 1/i)).toBeTruthy();
    expect(screen.getByText(/Document 2/i)).toBeTruthy();
  });

  it('calls onSelectDocument when a document is clicked', () => {
    const onSelectDocumentMock = jest.fn();
    render(<DocumentList documents={mockDocuments} selectedDocument={null} onSelectDocument={onSelectDocumentMock} />);
    
    fireEvent.click(screen.getByText(/Document 1/i));
    expect(onSelectDocumentMock).toHaveBeenCalledWith(mockDocuments[0]);
  });

  it('shows a hint when there are no documents', () => {
    render(<DocumentList documents={[]} selectedDocument={null} onSelectDocument={jest.fn()} />);
    expect(screen.getByText(/No documents yet/i)).toBeTruthy();
  });

  it('shows the row count when known', () => {
    render(<DocumentList documents={[{ id: '3', name: 'Sales', rowCount: 42 }]} selectedDocument={null} onSelectDocument={jest.fn()} />);
    expect(screen.getByText('42 rows')).toBeTruthy();
  });

  it('calls onDeleteDocument, not onSelectDocument, when delete is clicked', () => {
    const onSelect = jest.fn();
    const onDelete = jest.fn();
    render(<DocumentList documents={mockDocuments} selectedDocument={null} onSelectDocument={onSelect} onDeleteDocument={onDelete} />);

    fireEvent.click(screen.getByLabelText('Delete Document 2'));
    expect(onDelete).toHaveBeenCalledWith(mockDocuments[1]);
    expect(onSelect).not.toHaveBeenCalled();
  });

  it('has no delete buttons without onDeleteDocument', () => {
    render(<DocumentList documents={mockDocuments} selectedDocument={null} onSelectDocument={jest.fn()} />);
    expect(screen.queryByLabelText(/Delete/)).toBeNull();
  });
});
