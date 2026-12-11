import { Navigate, useLocation } from 'react-router-dom';
import { ShieldAlert } from 'lucide-react';
import { useAuth } from '../auth/AuthContext';
import type { RoleName } from '../types/mes';
import type { ReactNode } from 'react';

interface ProtectedRouteProps {
  children: ReactNode;
  allowedRoles?: RoleName[];
}

export function ProtectedRoute({ children, allowedRoles }: ProtectedRouteProps) {
  const { isAuthenticated, isLoading, hasRole } = useAuth();
  const location = useLocation();

  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#F4F7F5] text-slate-700">
        <div className="flex flex-col items-center gap-3 rounded-xl border border-[#E2E8E5] bg-white px-8 py-6 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="h-8 w-8 animate-spin rounded-full border-2 border-slate-200 border-t-[#047857]" />
          <p className="text-sm font-medium tracking-wide text-slate-600">
            Oturum doğrulanıyor...
          </p>
        </div>
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location }} replace />;
  }

  if (allowedRoles && allowedRoles.length > 0 && !hasRole(...allowedRoles)) {
    return (
      <div className="flex min-h-[60vh] flex-col items-center justify-center p-6 text-center">
        <div className="max-w-md rounded-xl border border-red-200 bg-white p-8 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
          <div className="mx-auto mb-4 flex h-12 w-12 items-center justify-center rounded-xl border border-red-200 bg-red-50 text-red-700">
            <ShieldAlert className="h-6 w-6" />
          </div>
          <h2 className="text-lg font-bold text-slate-900">Yetkisiz Erişim</h2>
          <p className="mt-2 text-sm text-slate-600">
            Bu sayfayı görüntülemek için gerekli rol yetkisine sahip değilsiniz.
          </p>
        </div>
      </div>
    );
  }

  return <>{children}</>;
}
