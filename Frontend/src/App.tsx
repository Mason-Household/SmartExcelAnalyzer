import React, { useCallback, useEffect, useRef, useState } from 'react';
import { ThemeProvider, createTheme, CssBaseline } from '@mui/material';
import { Paper, Snackbar, Alert, Box, Button, Typography } from '@mui/material';
import axios from 'axios';
import { useAuth } from 'react-oidc-context';
import { buildLogoutUrl } from './auth/authConfig';
import { deleteDocument, listDocuments, submitQuery, uploadFile } from './services/analysisApi.ts';
import DocumentList from './components/DocumentList/DocumentList';
import FileUpload from './components/FileUpload/FileUpload';
import QueryForm from './components/QueryForm/QueryForm';
import QueryResult from './components/QueryResult/QueryResult.tsx';
import { Document } from './interfaces/Document.tsx';
import ThemeSwitch from './components/ThemeSwitch/ThemeSwitch.tsx';
import { ThemeMode, ThemeModeEnum } from './components/ThemeSwitch/ThemeMode.tsx';
import { SubmitQueryResult } from './components/QueryResult/QueryResultProps.tsx';

const originalTheme = createTheme({
  palette: {
    mode: ThemeModeEnum.LIGHT,
    primary: {
      main: '#1976d2',
    },
    secondary: {
      main: '#dc004e',
    },
    background: {
      default: '#f0f4f8',
    },
    text: {
      primary: '#000000',
      secondary: '#6c6c6c',
    },
  },
}, {
  palette: {
    mode: ThemeModeEnum.DARK,
    primary: {
      main: '#bb86fc',
    },
    secondary: {
      main: '#03dac6',
    },
    background: {
      default: '#121212',
      paper: '#1e1e1e',
    },
    text: {
      primary: '#ffffff',
      secondary: '#b0b0b0',
    },
  },
});

function SmartExcelAnalyzerApp() {
  const auth = useAuth();
  const profile = auth.user?.profile;
  const signedInAs = profile?.email ?? profile?.preferred_username ?? profile?.name ?? profile?.sub;

  const handleSignOut = async () => {
    const cognitoLogoutUrl = buildLogoutUrl();
    if (cognitoLogoutUrl) {
      await auth.removeUser();
      window.location.assign(cognitoLogoutUrl);
    } else {
      await auth.signoutRedirect();
    }
  };

  const [theme, setTheme] = useState(originalTheme);
  const [toastOpen, setToastOpen] = useState(false);
  const [toastMessage, setToastMessage] = useState('');
  const [documents, setDocuments] = useState<Document[]>([]);
  const [queryResult, setQueryResult] = useState<SubmitQueryResult | null>(null);
  const [selectedDocument, setSelectedDocument] = useState<Document | null>(null);
  const [toastSeverity, setToastSeverity] = useState<'success' | 'error'>('success');

  // The selection as it is now, for async handlers that finish after the user has moved on.
  const selectedIdRef = useRef<string | null>(null);
  selectedIdRef.current = selectedDocument?.id ?? null;

  // Every list change (load, upload, delete) bumps this; a list response that
  // started before a later change is stale and is dropped.
  const listRevision = useRef(0);
  const refreshDocuments = useCallback(async () => {
    const revision = ++listRevision.current;
    const docs = await listDocuments();
    if (revision === listRevision.current) setDocuments(docs);
  }, []);

  // The list comes from the server, so it survives a refresh and follows the account.
  const signedInUserId = profile?.sub;
  useEffect(() => {
    if (!signedInUserId) return;
    refreshDocuments().catch((error) => {
      console.error('Loading documents failed:', error);
      showToast('Could not load your documents', 'error');
    });
    // Invalidate the load if the user changes before it returns.
    return () => { listRevision.current++; };
  }, [signedInUserId, refreshDocuments]);

  const handleFileUpload = async (file: File) => {
    try {
      const res = await uploadFile(file);
      listRevision.current++;
      setDocuments((current) => [{ id: res, name: file.name }, ...current]);
      showToast('File uploaded successfully', 'success');
      // Pick up the stored row count and upload time.
      refreshDocuments().catch(() => undefined);
    } catch (error) {
      console.error('File upload failed:', error);
      showToast('File upload failed', 'error');
    }
  };

  const removeFromList = (documentId: string) => {
    listRevision.current++;
    setDocuments((current) => current.filter((d) => d.id !== documentId));
    if (selectedIdRef.current === documentId) {
      selectedIdRef.current = null;
      setSelectedDocument(null);
      setQueryResult(null);
    }
  };

  const handleDocumentDelete = async (document: Document) => {
    if (!window.confirm(`Delete "${document.name}"? This removes it from your account.`)) return;
    try {
      await deleteDocument(document.id);
      removeFromList(document.id);
      showToast('Document deleted', 'success');
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 404) {
        removeFromList(document.id);
        return;
      }
      console.error('Delete failed:', error);
      showToast('Could not delete the document', 'error');
    }
  };

  const handleDocumentSelect = (document: Document) => {
    setSelectedDocument(document);
    setQueryResult(null);
  };

  const handleQuerySubmit = async (question: string) => {
    if (!selectedDocument) return;
    const documentId = selectedDocument.id;
    try {
      const result = await submitQuery(question, documentId);
      // Don't show an answer under a document the user has since switched away from.
      if (selectedIdRef.current !== documentId) return;
      setQueryResult({
        ...result,
        relevantRows: result.relevantRows || [],
      });
    } catch (error) {
      console.error('Query submission failed:', error);
      // 404: the document isn't stored under this account (for example, it was
      // uploaded before per-user storage, or by someone else).
      const notFound = axios.isAxiosError(error) && error.response?.status === 404;
      if (notFound) removeFromList(documentId);
      showToast(notFound ? 'That document is not available. Please upload it again.' : 'Query submission failed', 'error');
    }
  };

  const showToast = (message: string, severity: 'success' | 'error') => {
    setToastMessage(message);

    setToastSeverity(severity);
    setToastOpen(true);
  };

  const handleToastClose = (_event?: React.SyntheticEvent | Event, reason?: string) => {
    if (reason === 'clickaway') return;
    setToastOpen(false);
  };

  const [themeMode, setThemeMode] = useState<ThemeMode>({ mode: ThemeModeEnum.DARK });

  useEffect(() => {
    setTheme(createTheme({
      palette: {
        mode: themeMode.mode,
      },
    }));
  }, [themeMode]);

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Box
        sx={{
          minHeight: '100vh',
          width: '100vw',
          display: 'flex',
          justifyContent: 'center',
          alignItems: 'center',
          bgcolor: 'background.default',
        }}
      >
        <Box
          sx={{
            width: '100%',
            maxWidth: '600px',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            gap: 3,
            p: 3,
          }}
        >
          <Box
            sx={{
              width: '100%',
              display: 'flex',
              justifyContent: 'flex-end',
              alignItems: 'center',
              gap: 2,
            }}
          >
            {signedInAs && (
              <Typography variant="body2" color="text.secondary">
                Signed in as {signedInAs}
              </Typography>
            )}
            <Button size="small" variant="outlined" onClick={() => void handleSignOut()}>
              Sign out
            </Button>
          </Box>
          <Paper
            elevation={3}
            sx={{
              p: 3,
              width: '100%',
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
            }}
          >
            <FileUpload onFileUpload={handleFileUpload} />
            <Box 
              sx={{ 
                mt: 2, 
                width: '100%' 
              }}
            >
              <DocumentList
                documents={documents}
                selectedDocument={selectedDocument}
                onSelectDocument={handleDocumentSelect}
                onDeleteDocument={handleDocumentDelete}
              />
            </Box>
            <Box 
              sx={{ 
                mt: 2, 
                width: '100%',
                display: 'flex',
                justifyContent: 'space-between',
              }}
            >
              <QueryForm
                onQuerySubmit={handleQuerySubmit}
                isDocumentSelected={!!selectedDocument}
              />
              <ThemeSwitch 
                themeMode={themeMode} 
                setThemeMode={setThemeMode} 
              />
            </Box>
          </Paper>
          {queryResult && (
            <Paper elevation={3} sx={{ p: 3, width: '100%'}}>
              <QueryResult result={queryResult} />
            </Paper>
          )}
        </Box>
      </Box>
      <Snackbar 
        open={toastOpen} 
        autoHideDuration={6000} 
        onClose={handleToastClose}
      >
        <Alert 
          onClose={handleToastClose} 
          severity={toastSeverity} 
          sx={{ width: '100%' }}
        >
          {toastMessage}
        </Alert>
      </Snackbar>
    </ThemeProvider>
  );
}

export default SmartExcelAnalyzerApp;