import { lazy } from 'react'
import { BrowserRouter, Route, Routes } from 'react-router-dom'
import { AuthProvider } from './auth/AuthProvider'
import { ErrorBoundary } from './components/ErrorBoundary'
import { Layout } from './components/Layout'
import { ProtectedRoute } from './components/ProtectedRoute'
import { RoleRoute } from './components/RoleRoute'
import { ToastProvider } from './components/ui/Toast'
import { ThemeProvider } from './theme/ThemeProvider'

const DashboardPage = lazy(() =>
  import('./pages/DashboardPage').then((module) => ({ default: module.DashboardPage })),
)
const ExamImportPage = lazy(() =>
  import('./pages/ExamImportPage').then((module) => ({ default: module.ExamImportPage })),
)
const ExamPracticePage = lazy(() =>
  import('./pages/ExamPracticePage').then((module) => ({ default: module.ExamPracticePage })),
)
const ExamViewPage = lazy(() =>
  import('./pages/ExamViewPage').then((module) => ({ default: module.ExamViewPage })),
)
const FriendProgressPage = lazy(() =>
  import('./pages/FriendProgressPage').then((module) => ({ default: module.FriendProgressPage })),
)
const FriendsPage = lazy(() =>
  import('./pages/FriendsPage').then((module) => ({ default: module.FriendsPage })),
)
const GuideEditPage = lazy(() =>
  import('./pages/GuideEditPage').then((module) => ({ default: module.GuideEditPage })),
)
const GuideImportPage = lazy(() =>
  import('./pages/GuideImportPage').then((module) => ({ default: module.GuideImportPage })),
)
const GuideViewPage = lazy(() =>
  import('./pages/GuideViewPage').then((module) => ({ default: module.GuideViewPage })),
)
const LandingPage = lazy(() =>
  import('./pages/LandingPage').then((module) => ({ default: module.LandingPage })),
)
const LoginPage = lazy(() =>
  import('./pages/LoginPage').then((module) => ({ default: module.LoginPage })),
)
const ModerationPage = lazy(() =>
  import('./pages/ModerationPage').then((module) => ({ default: module.ModerationPage })),
)
const NotFoundPage = lazy(() =>
  import('./pages/NotFoundPage').then((module) => ({ default: module.NotFoundPage })),
)
const ProfilePage = lazy(() =>
  import('./pages/ProfilePage').then((module) => ({ default: module.ProfilePage })),
)
const ProposeNoteEditPage = lazy(() =>
  import('./pages/ProposeNoteEditPage').then((module) => ({ default: module.ProposeNoteEditPage })),
)
const RankingPage = lazy(() =>
  import('./pages/RankingPage').then((module) => ({ default: module.RankingPage })),
)
const RegisterPage = lazy(() =>
  import('./pages/RegisterPage').then((module) => ({ default: module.RegisterPage })),
)
const SearchPage = lazy(() =>
  import('./pages/SearchPage').then((module) => ({ default: module.SearchPage })),
)
const SubjectDetailPage = lazy(() =>
  import('./pages/SubjectDetailPage').then((module) => ({ default: module.SubjectDetailPage })),
)
const SubmitResourcePage = lazy(() =>
  import('./pages/SubmitResourcePage').then((module) => ({ default: module.SubmitResourcePage })),
)

function App() {
  return (
    <ThemeProvider>
      <ErrorBoundary>
        <ToastProvider>
          <AuthProvider>
            <BrowserRouter>
              <Routes>
                <Route element={<Layout />}>
                  <Route index element={<LandingPage />} />
                  <Route path="/login" element={<LoginPage />} />
                  <Route path="/register" element={<RegisterPage />} />
                  <Route path="/dashboard" element={<DashboardPage />} />
                  <Route path="/buscar" element={<SearchPage />} />
                  <Route path="/ranking" element={<RankingPage />} />
                  <Route path="/subjects/:subjectId" element={<SubjectDetailPage />} />
                  <Route path="/exams/:examId" element={<ExamViewPage />} />
                  <Route path="/guides/:guideId" element={<GuideViewPage />} />
                  <Route path="/subjects/:subjectId/practice/:mode" element={<ExamPracticePage />} />

                  <Route element={<ProtectedRoute />}>
                    <Route path="/perfil" element={<ProfilePage />} />
                    <Route path="/amigos" element={<FriendsPage />} />
                    <Route path="/amigos/:friendUserId" element={<FriendProgressPage />} />
                    <Route path="/resources/new" element={<SubmitResourcePage />} />
                    <Route path="/notes/:noteId/propose" element={<ProposeNoteEditPage />} />
                    <Route path="/exams/import" element={<ExamImportPage />} />
                    <Route path="/guides/import" element={<GuideImportPage />} />
                  </Route>

                  <Route element={<RoleRoute roles={['Moderator', 'Admin']} />}>
                    <Route path="/moderation" element={<ModerationPage />} />
                    <Route path="/guides/:guideId/edit" element={<GuideEditPage />} />
                  </Route>

                  <Route path="*" element={<NotFoundPage />} />
                </Route>
              </Routes>
            </BrowserRouter>
          </AuthProvider>
        </ToastProvider>
      </ErrorBoundary>
    </ThemeProvider>
  )
}

export default App
