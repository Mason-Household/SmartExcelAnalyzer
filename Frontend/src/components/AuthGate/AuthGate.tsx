import React, { useEffect } from 'react';
import { useAuth } from 'react-oidc-context';
import { Box, Button, CircularProgress, Paper, Typography } from '@mui/material';

/** Shows the app only to signed-in users; everyone else gets a sign-in screen. */
const AuthGate: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const auth = useAuth();

  // If silent renewal fails, the library still reports the user as signed in after the
  // access token expires. Drop the expired user so the gate offers sign-in again
  // instead of showing an app whose API calls all return 401.
  useEffect(() => {
    return auth.events.addAccessTokenExpired(() => {
      void auth.removeUser();
    });
  }, [auth.events, auth.removeUser]);

  const hasValidSession = auth.isAuthenticated && !auth.user?.expired;

  if (auth.isLoading || auth.activeNavigator) {
    return (
      <Box sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
        <CircularProgress aria-label="Signing in" />
      </Box>
    );
  }

  if (hasValidSession) return <>{children}</>;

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
