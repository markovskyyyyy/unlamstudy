import { Suspense, useCallback, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/authContext'
import type { NotificationSummary } from '../types/api'
import { BackendStatusIndicator } from './BackendStatusIndicator'
import { NotificationBell } from './NotificationBell'
import { ProjectDisclaimer } from './ProjectDisclaimer'
import { ThemeToggle } from './ThemeToggle'
import { Spinner } from './ui/Feedback'
import { BookOpenIcon, StarIcon } from './ui/Icons'

const navigation = [
  { to: '/', label: 'Inicio', end: true },
  { to: '/dashboard', label: 'Materias' },
  { to: '/buscar', label: 'Buscar' },
  { to: '/ranking', label: 'Ranking' },
]

const currentYear = new Date().getFullYear()

function navLinkClass({ isActive }: { isActive: boolean }): string {
  const base = 'rounded-lg px-3 py-2 text-sm font-medium transition-colors'
  return isActive
    ? `${base} bg-accent-soft text-accent-text`
    : `${base} text-secondary hover:bg-inset hover:text-primary`
}

function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('')
}

export function Layout() {
  const { user, isAuthenticated, isModerator, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)
  const [pendingRequestsCount, setPendingRequestsCount] = useState(0)
  const menuRef = useRef<HTMLDivElement>(null)

  const handleNotificationSummaryChange = useCallback((summary: NotificationSummary) => {
    setPendingRequestsCount(summary.pendingFriendRequestsCount)
  }, [])

  const closeMenus = () => {
    setMenuOpen(false)
    setMobileOpen(false)
  }

  useEffect(() => {
    if (!menuOpen) return

    const handlePointerDown = (event: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(event.target as Node)) {
        setMenuOpen(false)
      }
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMenuOpen(false)
    }

    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [menuOpen])

  const handleLogout = async () => {
    closeMenus()
    await logout()
    navigate('/')
  }

  return (
    <div className="flex min-h-screen flex-col">
      <header className="sticky top-0 z-40 border-b border-line/80 bg-surface/85 backdrop-blur-lg">
        <div className="container-page flex h-16 items-center gap-4">
          <Link to="/" onClick={closeMenus} className="flex shrink-0 items-center gap-2.5">
            <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-emerald-500 to-emerald-800 text-white shadow-sm">
              <BookOpenIcon className="h-5 w-5" />
            </span>
            <span className="hidden leading-tight sm:block">
              <span className="block text-[15px] font-bold tracking-tight text-primary">
                UNLaM Study
              </span>
              <span className="block text-[10px] font-medium uppercase tracking-widest text-muted">
                Ingeniería Informática
              </span>
            </span>
          </Link>

          <nav onClick={closeMenus} className="hidden flex-1 items-center gap-1 md:flex">
            {navigation.map((item) => (
              <NavLink key={item.to} to={item.to} end={item.end} className={navLinkClass}>
                {item.label}
              </NavLink>
            ))}
            {isAuthenticated && (
              <NavLink to="/amigos" className={navLinkClass}>
                <span className="inline-flex items-center gap-1.5">
                  Amigos
                  {pendingRequestsCount > 0 && (
                    <span className="flex h-4.5 min-w-4.5 items-center justify-center rounded-full bg-accent px-1 text-[10px] font-bold leading-none text-white">
                      {pendingRequestsCount > 9 ? '9+' : pendingRequestsCount}
                    </span>
                  )}
                </span>
              </NavLink>
            )}
            {isModerator && (
              <NavLink to="/moderation" className={navLinkClass}>
                Moderación
              </NavLink>
            )}
          </nav>

          <div className="ml-auto flex items-center gap-2">
            <BackendStatusIndicator />
            <ThemeToggle />
            {isAuthenticated && (
              <NotificationBell onSummaryChange={handleNotificationSummaryChange} />
            )}

            {isAuthenticated && (
              <Link
                to="/perfil"
                onClick={closeMenus}
                className="hidden items-center gap-2 rounded-xl border border-line bg-surface px-2.5 py-1.5 transition-colors hover:border-accent-border hover:bg-accent-soft/50 sm:flex"
              >
                <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-accent-soft-strong text-xs font-bold text-accent-text">
                  {initials(user?.fullName ?? '')}
                </span>
                <span className="max-w-[10rem] truncate text-xs font-semibold text-secondary">
                  {user?.reputationPoints ?? 0} pts
                </span>
              </Link>
            )}

            {isAuthenticated ? (
              <div ref={menuRef} className="relative">
                <button
                  type="button"
                  onClick={() => setMenuOpen((open) => !open)}
                  aria-haspopup="menu"
                  aria-expanded={menuOpen}
                  className="flex items-center gap-2 rounded-xl px-2 py-1.5 transition-colors hover:bg-inset"
                >
                  <span className="flex h-8 w-8 items-center justify-center rounded-full bg-gradient-to-br from-neutral-700 to-neutral-900 text-xs font-bold text-white">
                    {initials(user?.fullName ?? '')}
                  </span>
                  <span className="hidden max-w-[9rem] truncate text-sm font-medium text-secondary lg:block">
                    {user?.fullName}
                  </span>
                  <svg viewBox="0 0 20 20" fill="currentColor" className="h-4 w-4 text-faint">
                    <path
                      fillRule="evenodd"
                      d="M5.23 7.21a.75.75 0 0 1 1.06.02L10 11.17l3.71-3.94a.75.75 0 1 1 1.08 1.04l-4.25 4.5a.75.75 0 0 1-1.08 0l-4.25-4.5a.75.75 0 0 1 .02-1.06Z"
                      clipRule="evenodd"
                    />
                  </svg>
                </button>

                {menuOpen && (
                  <div
                    role="menu"
                    onClick={closeMenus}
                    className="absolute right-0 mt-2 w-64 rounded-2xl border border-line bg-elevated p-2 shadow-pop"
                  >
                    <div className="border-b border-line-faint px-3 py-2.5">
                      <p className="truncate text-sm font-semibold text-primary">{user?.fullName}</p>
                      <p className="truncate text-xs text-muted">{user?.email}</p>
                      <div className="mt-2 flex items-center gap-2">
                        <span className="badge bg-warning-soft text-warning">
                          <StarIcon className="h-3.5 w-3.5" />
                          {user?.reputationPoints} pts
                        </span>
                        <span className="badge bg-inset text-secondary">{user?.role}</span>
                      </div>
                    </div>

                    <div className="py-1">
                      <MenuLink to="/perfil">Mi perfil y progreso</MenuLink>
                      <MenuLink to="/amigos">Amigos y compañeros</MenuLink>
                      <MenuLink to="/resources/new">Enviar recurso</MenuLink>
                      <MenuLink to="/exams/import">Importar examen</MenuLink>
                      <MenuLink to="/guides/import">Importar guía</MenuLink>
                      {isModerator && <MenuLink to="/moderation">Panel de moderación</MenuLink>}
                    </div>

                    <div className="border-t border-line-faint pt-1">
                      <button
                        type="button"
                        role="menuitem"
                        onClick={handleLogout}
                        className="flex w-full items-center rounded-lg px-3 py-2 text-left text-sm font-medium text-danger transition-colors hover:bg-danger-soft"
                      >
                        Cerrar sesión
                      </button>
                    </div>
                  </div>
                )}
              </div>
            ) : (
              <div className="hidden items-center gap-2 sm:flex">
                <Link to="/login" className="btn btn-ghost btn-sm">
                  Ingresar
                </Link>
                <Link to="/register" className="btn btn-primary btn-sm">
                  Crear cuenta
                </Link>
              </div>
            )}

            <button
              type="button"
              onClick={() => setMobileOpen((open) => !open)}
              aria-label="Abrir menú"
              aria-expanded={mobileOpen}
              className="rounded-lg p-2 text-muted transition-colors hover:bg-inset md:hidden"
            >
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" className="h-5 w-5">
                {mobileOpen ? (
                  <path strokeLinecap="round" d="M6 6l12 12M18 6L6 18" />
                ) : (
                  <path strokeLinecap="round" d="M4 7h16M4 12h16M4 17h16" />
                )}
              </svg>
            </button>
          </div>
        </div>

        {mobileOpen && (
          <div onClick={closeMenus} className="border-t border-line-faint bg-surface px-4 py-3 md:hidden">
            <nav className="flex flex-col gap-1">
              {navigation.map((item) => (
                <NavLink key={item.to} to={item.to} end={item.end} className={navLinkClass}>
                  {item.label}
                </NavLink>
              ))}
              {isAuthenticated && (
                <NavLink to="/amigos" className={navLinkClass}>
                  <span className="inline-flex items-center gap-1.5">
                    Amigos
                    {pendingRequestsCount > 0 && (
                      <span className="flex h-4.5 min-w-4.5 items-center justify-center rounded-full bg-accent px-1 text-[10px] font-bold leading-none text-white">
                        {pendingRequestsCount > 9 ? '9+' : pendingRequestsCount}
                      </span>
                    )}
                  </span>
                </NavLink>
              )}
              {isModerator && (
                <NavLink to="/moderation" className={navLinkClass}>
                  Moderación
                </NavLink>
              )}
              {!isAuthenticated && (
                <div className="mt-2 flex gap-2 border-t border-line-faint pt-3">
                  <Link to="/login" className="btn btn-secondary flex-1">
                    Ingresar
                  </Link>
                  <Link to="/register" className="btn btn-primary flex-1">
                    Registrarse
                  </Link>
                </div>
              )}
            </nav>
          </div>
        )}
      </header>

      <main className="container-page flex-1 py-8">
        <Suspense
          fallback={
            <div className="card flex min-h-48 items-center justify-center p-8">
              <Spinner label="Cargando página…" />
            </div>
          }
        >
          <Outlet />
        </Suspense>
      </main>

      <footer className="mt-10 border-t border-line bg-surface">
        <div className="container-page grid gap-8 py-10 sm:grid-cols-2 lg:grid-cols-4">
          <div className="sm:col-span-2">
            <div className="flex items-center gap-2.5">
              <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-emerald-600 text-white">
                <BookOpenIcon className="h-4 w-4" />
              </span>
              <span className="font-bold text-primary">UNLaM Study</span>
            </div>
            <p className="mt-3 max-w-sm text-sm leading-relaxed text-muted">
              La comunidad de estudio de Ingeniería en Informática de la UNLaM. Apuntes, exámenes y
              guías creados por estudiantes, para estudiantes.
            </p>
          </div>

          <div>
            <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">Explorar</h3>
            <ul className="mt-3 space-y-2 text-sm">
              <li><Link to="/dashboard" className="text-secondary hover:text-accent-text">Materias</Link></li>
              <li><Link to="/buscar" className="text-secondary hover:text-accent-text">Búsqueda global</Link></li>
              <li><Link to="/ranking" className="text-secondary hover:text-accent-text">Ranking</Link></li>
            </ul>
          </div>

          <div>
            <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">Comunidad</h3>
            <ul className="mt-3 space-y-2 text-sm">
              <li><Link to="/amigos" className="text-secondary hover:text-accent-text">Amigos y compañeros</Link></li>
              <li><Link to="/resources/new" className="text-secondary hover:text-accent-text">Compartir apunte</Link></li>
              <li><Link to="/exams/import" className="text-secondary hover:text-accent-text">Importar examen</Link></li>
              <li><Link to="/guides/import" className="text-secondary hover:text-accent-text">Importar guía</Link></li>
            </ul>
          </div>
        </div>

        <div className="border-t border-line-faint">
          <div className="container-page space-y-2 py-4 text-xs text-muted">
            <ProjectDisclaimer />
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span>© {currentYear} UNLaM Study · Proyecto académico independiente</span>
              <span>Hecho por y para estudiantes</span>
            </div>
          </div>
        </div>
      </footer>
    </div>
  )
}

function MenuLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <Link
      to={to}
      role="menuitem"
      className="flex items-center rounded-lg px-3 py-2 text-sm text-secondary transition-colors hover:bg-inset"
    >
      {children}
    </Link>
  )
}
