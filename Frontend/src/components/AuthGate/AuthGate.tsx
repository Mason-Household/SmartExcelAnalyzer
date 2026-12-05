import React from 'react';
import { useAuth } from 'react-oidc-context';
import { Box, Button, CircularProgress, Paper, Typography } from '@mui/material';

/** Shows the app only to signed-in users; everyone else gets a sign-in screen. */
const AuthGate: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const auth = useAuth();

  if (auth.isLoading || auth.activeNavigator) {
    return (
      <Box sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
        <CircularProgress aria-label="Signing in" />
      </Box>
    );
  }

  if (auth.isAuthenticated) return <>{children}</>;

  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
      <Paper elevation={3} sx={{ p: 4, maxWidth: 420, textAlign: 'center' }}>
        <Typography variant="h5" gutterBottom>
          Smart Excel Analyzer
        </Typography>
        <Typography variant="body1" sx={{ mb: 3 }}>
          Sign in to upload spreadsheets and ask questions about them.
        </Typography>
        {auth.error && (
          <Typography variant="body2" color="error" sx={{ mb: 2 }}>
            Sign-in failed: {auth.error.message}
          </Typography>
        )}
        <Button variant="contained" onClick={() => void auth.signinRedirect()}>
          Sign in
        </Button>
      </Paper>
    </Box>
  );
};

export default AuthGate;
