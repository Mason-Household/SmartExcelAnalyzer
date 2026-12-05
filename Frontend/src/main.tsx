import './index.css'
import SmartExcelAnalyzerApp from './App.tsx'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { AuthProvider } from 'react-oidc-context'
import { oidcConfig } from './auth/authConfig'
import AuthGate from './components/AuthGate/AuthGate'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <AuthProvider {...oidcConfig}>
      <AuthGate>
        <SmartExcelAnalyzerApp />
      </AuthGate>
    </AuthProvider>
  </StrictMode>,
);
