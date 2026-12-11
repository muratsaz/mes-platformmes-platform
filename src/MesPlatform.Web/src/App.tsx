import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider } from './auth/AuthContext';
import { ToastProvider } from './components/ToastContext';
import { SignalRProvider } from './realtime/SignalRContext';
import { ProtectedRoute } from './components/ProtectedRoute';
import { Layout } from './components/Layout';
import { LoginPage } from './pages/LoginPage';
import { DashboardPage } from './pages/DashboardPage';
import { MachineDetailPage } from './pages/MachineDetailPage';
import { DowntimesPage } from './pages/DowntimesPage';
import { AlertsPage } from './pages/AlertsPage';
import { WorkOrdersPage } from './pages/WorkOrdersPage';
import { ReportsPage } from './pages/ReportsPage';
import { AdminPage } from './pages/AdminPage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 10000,
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
});

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <ToastProvider>
          <AuthProvider>
            <SignalRProvider>
              <Routes>
                <Route path="/login" element={<LoginPage />} />

                <Route
                  element={
                    <ProtectedRoute>
                      <Layout />
                    </ProtectedRoute>
                  }
                >
                  <Route path="/" element={<DashboardPage />} />
                  <Route path="/machines/:id" element={<MachineDetailPage />} />
                  <Route path="/downtimes" element={<DowntimesPage />} />
                  <Route path="/alerts" element={<AlertsPage />} />
                  <Route path="/work-orders" element={<WorkOrdersPage />} />
                  <Route path="/reports" element={<ReportsPage />} />
                  <Route
                    path="/admin"
                    element={
                      <ProtectedRoute allowedRoles={['Admin', 'ProductionManager']}>
                        <AdminPage />
                      </ProtectedRoute>
                    }
                  />
                </Route>

                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </SignalRProvider>
          </AuthProvider>
        </ToastProvider>
      </BrowserRouter>
    </QueryClientProvider>
  );
}

export default App;
