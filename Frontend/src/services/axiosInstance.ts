import axios from 'axios';
import { getEnv } from '../utils/getEnv';
import { getAccessToken } from '../auth/authConfig';
const baseUrl = getEnv('VITE_BASE_API_URL', 'http://localhost:81/networkhost/api') as string;

const axiosInstance = axios.create({
  baseURL: baseUrl,
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
  timeout: 30000,
});

// Every API call carries the signed-in user's token; the backend rejects calls without one.
axiosInstance.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

export default axiosInstance;
