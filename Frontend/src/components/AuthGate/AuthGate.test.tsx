import React from 'react';
import { render, screen, fireEvent } from '@testing-library/react';
import '@testing-library/jest-dom';
import AuthGate from './AuthGate';
import { useAuth } from 'react-oidc-context';

jest.mock('react-oidc-context', () => ({ useAuth: jest.fn() }));
const mockUseAuth = useAuth as jest.Mock;

const authState = (overrides: object) => ({
  isLoading: false,
  isAuthenticated: false,
  activeNavigator: undefined,
  error: undefined,
  user: undefined,
  signinRedirect: jest.fn().mockResolvedValue(undefined),
  removeUser: jest.fn().mockResolvedValue(undefined),
  events: { addAccessTokenExpired: jest.fn(() => jest.fn()) },
  ...overrides,
});

describe('AuthGate', () => {
  it('shows the app to a signed-in user', () => {
    mockUseAuth.mockReturnValue(authState({ isAuthenticated: true }));
    render(<AuthGate><div>the app</div></AuthGate>);
    expect(screen.getByText('the app')).toBeInTheDocument();
  });

  it('hides the app and offers sign-in to a signed-out user', () => {
    const state = authState({});
    mockUseAuth.mockReturnValue(state);
    render(<AuthGate><div>the app</div></AuthGate>);
    expect(screen.queryByText('the app')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(state.signinRedirect).toHaveBeenCalled();
  });

  it('shows a sign-in error', () => {
    mockUseAuth.mockReturnValue(authState({ error: new Error('bad state') }));
    render(<AuthGate><div>the app</div></AuthGate>);
    expect(screen.getByText(/Sign-in failed: bad state/)).toBeInTheDocument();
  });

  it('shows a spinner while sign-in is in progress', () => {
    mockUseAuth.mockReturnValue(authState({ isLoading: true }));
    render(<AuthGate><div>the app</div></AuthGate>);
    expect(screen.getByLabelText('Signing in')).toBeInTheDocument();
  });

  it('offers sign-in again when the session has expired', () => {
    mockUseAuth.mockReturnValue(authState({ isAuthenticated: true, user: { expired: true } }));
    render(<AuthGate><div>the app</div></AuthGate>);
    expect(screen.queryByText('the app')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  });

  it('clears the user when the access token expires', () => {
    const state = authState({ isAuthenticated: true, user: { expired: false } });
    mockUseAuth.mockReturnValue(state);
    render(<AuthGate><div>the app</div></AuthGate>);
    const onExpired = (state.events.addAccessTokenExpired as jest.Mock).mock.calls[0][0];
    onExpired();
    expect(state.removeUser).toHaveBeenCalled();
  });
});
