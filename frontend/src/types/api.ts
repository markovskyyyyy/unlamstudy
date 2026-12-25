export type UserRole = 'Student' | 'Moderator' | 'Admin'

export type ResourceType = 'Drive' | 'PdfLink' | 'Video' | 'Summary' | 'Note'

export type ResourceStatus = 'Pending' | 'Approved' | 'Rejected'

export type NoteProposalStatus = 'Pending' | 'Approved' | 'Rejected'

export interface AuthUser {
  userId: string
  email: string
  fullName: string
  role: UserRole
  reputationPoints: number
}

export interface AuthSession {
  user: AuthUser
  csrfToken: string
}

export interface AuthChallenge {
  challengeId: string
  email: string
  expiresAt: string
  resendAfterSeconds: number
}

export interface RegisterRequest {
  email: string
  password: string
  fullName: string
}

export interface LoginRequest {
  email: string
  password: string
}

/**
 * Resultado de iniciar sesión con credenciales: la API puede pedir un código o,
 * si la última verificación es reciente, abrir la sesión directamente.
 */
export type LoginStartResult =
  | { kind: 'challenge'; challenge: AuthChallenge }
  | { kind: 'session'; session: AuthSession }

export interface VerifyOtpRequest {
  challengeId: string
  code: string
}

export interface ResendOtpRequest {
  challengeId: string
}

export interface Unit {
  id: string
  subjectId: string
  unitNumber: number
  title: string
}

export interface Subject {
  id: string
  name: string
  code: string
  year: number
  units: Unit[]
  /**
   * Indica si el usuario autenticado la está cursando. Nunca es `true` para
   * una materia aprobada: ambos estados son excluyentes.
   */
  isMine: boolean
  /** Indica si el usuario autenticado la marcó como aprobada, con o sin nota. */
  isApproved: boolean
  /** Nota final entera de 4 a 10, o `null` si está aprobada sin nota. */
  grade: number | null
}

export interface Resource {
  id: string
  unitId: string
  title: string
  /** Enlace externo. Es null en los apuntes Markdown. */
  url: string | null
  resourceType: ResourceType
  status: ResourceStatus
  uploadedById: string
  createdAt: string
  /** Contenido Markdown crudo. Es null en los recursos que son enlaces. */
  content?: string | null
  /** Versión del contenido aprobado. */
  version?: number
  updatedAt?: string | null
  lastEditorId?: string | null
  reviewedAt?: string | null
  reviewNote?: string | null
}

export interface CreateResourceRequest {
  unitId: string
  title: string
  url: string
  resourceType: ResourceType
}

export interface CreateNoteRequest {
  unitId: string
  title: string
  content: string
}

export interface CreateNoteEditProposalRequest {
  title: string
  content: string
  changeSummary: string | null
}

export interface NoteEditProposal {
  id: string
  resourceId: string
  unitId: string
  subjectId: string
  subjectName: string
  unitNumber: number
  unitTitle: string
  currentTitle: string
  currentContent: string
  currentVersion: number
  proposedTitle: string
  proposedContent: string
  changeSummary: string | null
  authorId: string
  authorName: string
  createdAt: string
  baseVersion: number
  isStale: boolean
  status: NoteProposalStatus
  reviewedById?: string | null
  reviewedAt?: string | null
  reviewNote?: string | null
}

export type ExamType = 'Parcial1' | 'Parcial2' | 'Recuperatorio' | 'Final' | 'Practica'

export type ExamStatus = 'Pending' | 'Approved' | 'Rejected'

export type ExamSectionType =
  | 'MultipleChoice'
  | 'ClozeChoice'
  | 'Cloze'
  | 'Matching'
  | 'Unscramble'
  | 'Dialogue'
  | 'Open'

export interface ExamSummary {
  id: string
  subjectId: string
  title: string
  description: string
  examType: ExamType
  model: number
  status: ExamStatus
  uploadedById: string
  createdAt: string
  sectionCount: number
  itemCount: number
  scaleName: string
  reviewedAt?: string | null
  reviewNote?: string | null
}

export interface ExamItem {
  key: string
  prompt: string | null
  options: string[]
  selfAssessed: boolean
  points: number
  model: string | null
  /** Pasos del desarrollo modelo (solo en ítems autoevaluados). */
  steps: string[]
  /** Respuesta final del desarrollo (solo en ítems autoevaluados). */
  answer: string | null
}

export interface DialogueTurn {
  speaker: string
  text: string
  itemKey: string | null
}

export interface ExamSection {
  id: string
  type: ExamSectionType
  instruction: string
  pointsPerItem: number
  passage: string | null
  options: string[]
  items: ExamItem[]
  script: DialogueTurn[]
}

export interface ExamDetail {
  id: string
  subjectId: string
  title: string
  description: string
  examType: ExamType
  model: number
  status: ExamStatus
  uploadedById: string
  createdAt: string
  scaleName: string
  sections: ExamSection[]
}

export interface CreateExamRequest {
  subjectId: string
  content: string
}

export interface ExamAnswer {
  examId: string
  itemKey: string
  value: string
}

export interface GradeExamRequest {
  answers: ExamAnswer[]
}

export interface ExamItemResult {
  examId: string
  itemKey: string
  correct: boolean
  expected: string
  given: string
  points: number
  earnedPoints: number
}

export interface ExamGradeResponse {
  score: number
  total: number
  percentage: number
  grade: number
  scaleName: string
  results: ExamItemResult[]
}

export type GuideStatus = 'Pending' | 'Approved' | 'Rejected'

export type GuideBlockType = 'Paragraph' | 'Heading' | 'List'

export interface GuideBlock {
  type: GuideBlockType
  text: string | null
  items: string[]
}

export interface GuideTrueFalseQuestion {
  statement: string
}

export interface GuideMultipleChoiceQuestion {
  prompt: string
  options: string[]
}

export interface GuideTopic {
  number: number
  title: string
  content: GuideBlock[]
  trueFalse: GuideTrueFalseQuestion[]
  multipleChoice: GuideMultipleChoiceQuestion[]
}

export interface GuideSummary {
  id: string
  subjectId: string
  title: string
  description: string
  status: GuideStatus
  uploadedById: string
  createdAt: string
  updatedAt: string | null
  topicCount: number
  questionCount: number
  reviewedAt?: string | null
  reviewNote?: string | null
}

export interface GuideDetail {
  id: string
  subjectId: string
  title: string
  description: string
  status: GuideStatus
  uploadedById: string
  createdAt: string
  updatedAt: string | null
  topics: GuideTopic[]
}

export interface CreateGuideRequest {
  subjectId: string
  content: string
}

export interface UpdateGuideRequest {
  content: string
}

export interface GuideSource {
  id: string
  subjectId: string
  title: string
  description: string
  status: GuideStatus
  content: string
}

export type GuideQuizKind = 'TrueFalse' | 'MultipleChoice'

export interface CheckGuideAnswerRequest {
  topicNumber: number
  block: GuideQuizKind
  index: number
  answer: string
}

export interface GuideCheckResult {
  correct: boolean
  correctAnswer: string
  explanation: string
}

/* -------------------------------------------------------------------------- */
/* Perfil, actividad, descubrimiento y moderación                             */
/* -------------------------------------------------------------------------- */

export interface ApprovedSubject {
  subjectId: string
  name: string
  code: string
  year: number
  /** Nota final entera de 4 a 10, o `null` si todavía no se cargó. */
  grade: number | null
  approvedAt: string
}

export interface UserProfile {
  id: string
  email: string
  fullName: string
  role: UserRole
  reputationPoints: number
  createdAt: string
  approvedContributions: number
  pendingContributions: number
  rejectedContributions: number
  approvedSubjectCount: number
  averageSubjectGrade: number | null
  approvedSubjects: ApprovedSubject[]
}

export interface UpdateProfileRequest {
  fullName: string
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}

export interface LearningSummary {
  examAttempts: number
  guidesCompleted: number
  totalPointsEarned: number
  totalPointsPossible: number
  averageExamGrade: number
  averageGuidePercentage: number
}

export type ActivityType = 'Exam' | 'Guide'

export interface ActivityItem {
  type: ActivityType
  targetId: string
  subjectId: string
  subjectName: string
  title: string
  score: number
  total: number
  percentage: number
  grade: number | null
  createdAt: string
}

export interface SubjectProgress {
  subjectId: string
  subjectName: string
  subjectCode: string
  guidesCompleted: number
  examsTaken: number
  averageGrade: number
}

export interface MyActivity {
  summary: LearningSummary
  recent: ActivityItem[]
  subjects: SubjectProgress[]
}

export type SubmissionKind = 'Resource' | 'Exam' | 'Guide'

export interface MySubmission {
  id: string
  kind: SubmissionKind
  subjectId: string
  subjectName: string
  title: string
  status: ResourceStatus
  createdAt: string
  reviewedAt: string | null
  reviewNote: string | null
}

export interface MySubmissions {
  approved: number
  pending: number
  rejected: number
  items: MySubmission[]
}

export interface PlatformStats {
  subjects: number
  units: number
  approvedResources: number
  approvedExams: number
  approvedGuides: number
  students: number
  examAttempts: number
  guideCompletions: number
}

export interface LeaderboardEntry {
  position: number
  userId: string
  fullName: string
  role: UserRole
  reputationPoints: number
  approvedContributions: number
}

export type SearchResultKind = 'Subject' | 'Guide' | 'Exam' | 'Resource'

export interface SearchResult {
  kind: SearchResultKind
  id: string
  subjectId: string
  subjectName: string
  title: string
  subtitle: string
  url: string | null
  createdAt: string
}

export interface SearchResults {
  query: string
  total: number
  results: SearchResult[]
}

export interface SubjectUnitOverview {
  id: string
  unitNumber: number
  title: string
  resourceCount: number
}

export interface RelatedSubject {
  id: string
  name: string
  code: string
  year: number
  isApproved: boolean
  isMine: boolean
}

export interface ElectiveOption {
  key: string
  code: string
  name: string
  weeklyHours: number
}

export interface SubjectOverview {
  id: string
  name: string
  code: string
  year: number
  /** `true` solo si la materia está en curso; las aprobadas lo tienen en `false`. */
  isMine: boolean
  isApproved: boolean
  /** Nota final de 4 a 10, o `null` si está aprobada sin nota. */
  grade: number | null
  resourceCount: number
  examCount: number
  guideCount: number
  myCompletedGuides: number
  myExamAttempts: number
  units: SubjectUnitOverview[]
  prerequisites: RelatedSubject[]
  unlocks: RelatedSubject[]
  electiveOptions: ElectiveOption[]
}

export type UnitProposalStatus = 'Pending' | 'Approved' | 'Rejected'

export interface UnitProposalItem {
  /** Unidad existente que se renombra o reordena; `null` si la unidad es nueva. */
  existingUnitId: string | null
  unitNumber: number
  title: string
}

export interface SaveUnitProposalRequest {
  units: UnitProposalItem[]
  changeSummary: string | null
}

/** Propuesta de estructura completa de unidades de una materia. */
export interface UnitProposal {
  id: string
  subjectId: string
  subjectName: string
  authorId: string
  authorName: string
  changeSummary: string | null
  status: UnitProposalStatus
  createdAt: string
  updatedAt: string | null
  reviewedById: string | null
  reviewedAt: string | null
  reviewNote: string | null
  units: UnitProposalItem[]
}

export interface RecordExamAttemptRequest {
  answers: ExamAnswer[]
}

export interface ExamAttemptResult {
  attemptId: string
  score: number
  total: number
  percentage: number
  grade: number
  scaleName: string
}

export interface RecordGuideCompletionRequest {
  correctAnswers: number
  totalQuestions: number
}

export interface GuideCompletionResult {
  completionId: string
  correctAnswers: number
  totalQuestions: number
  percentage: number
}

export interface RejectItemRequest {
  reason: string | null
}

/* -------------------------------------------------------------------------- */
/* Votación anónima de dificultad y modalidad por materia                     */
/* -------------------------------------------------------------------------- */

export type RecommendedModality = 'Cuatrimestre' | 'Verano' | 'Libre'

export interface MySubjectVote {
  difficulty: number
  recommendedModality: RecommendedModality
  updatedAt: string
}

export interface DifficultyCount {
  level: number
  count: number
}

export interface ModalityCount {
  modality: RecommendedModality
  count: number
}

export interface VoteSummary {
  totalVotes: number
  averageDifficulty: number | null
  recommendedModality: RecommendedModality | null
  difficultyDistribution: DifficultyCount[]
  modalityDistribution: ModalityCount[]
  myVote: MySubjectVote | null
}

export interface ElectiveVoteSummary {
  key: string
  code: string
  name: string
  weeklyHours: number
  votes: VoteSummary
}

export interface SubjectVotes {
  subjectId: string
  subjectCode: string
  isElectiveSlot: boolean
  summary: VoteSummary | null
  electives: ElectiveVoteSummary[]
}

export interface UpsertSubjectVoteRequest {
  difficulty: number
  recommendedModality: RecommendedModality
  electiveKey?: string | null
}

/* -------------------------------------------------------------------------- */
/* Amigos, compañeros y notificaciones                                        */
/* -------------------------------------------------------------------------- */

export type FriendshipStatus = 'Pending' | 'Accepted' | 'Rejected'

export type FriendRelationshipStatus =
  | 'None'
  | 'OutgoingPending'
  | 'IncomingPending'
  | 'Friends'

export type FriendRequestDirection = 'Incoming' | 'Outgoing'

export interface StudentSearchResult {
  userId: string
  fullName: string
  emailHint: string
  role: UserRole
  reputationPoints: number
  relationshipStatus: FriendRelationshipStatus
  friendshipId: string | null
}

export interface FriendRequest {
  friendshipId: string
  userId: string
  fullName: string
  emailHint: string
  role: UserRole
  reputationPoints: number
  direction: FriendRequestDirection
  status: FriendshipStatus
  createdAt: string
}

export interface FriendRequestsOverview {
  incoming: FriendRequest[]
  outgoing: FriendRequest[]
}

export interface FriendSubjectBadge {
  subjectId: string
  name: string
  code: string
  year: number
  isSharedWithMe: boolean
}

export interface FriendSummary {
  friendshipId: string
  userId: string
  fullName: string
  emailHint: string
  role: UserRole
  reputationPoints: number
  friendsSince: string
  currentSubjectsCount: number
  approvedSubjectsCount: number
  commonCurrentSubjectsCount: number
  currentSubjects: FriendSubjectBadge[]
}

export interface FriendApprovedSubject {
  subjectId: string
  name: string
  code: string
  year: number
  grade: number | null
  approvedAt: string
  isApprovedByMe: boolean
}

export interface FriendSubjectActivity {
  subjectId: string
  subjectName: string
  subjectCode: string
  guidesCompleted: number
  examsTaken: number
  averageGrade: number
}

export interface FriendComparison {
  myCurrentSubjectsCount: number
  myApprovedSubjectsCount: number
  myExamAttempts: number
  myGuidesCompleted: number
  sharedApprovedSubjectsCount: number
  sharedCurrentSubjects: FriendSubjectBadge[]
}

export interface FriendSharedProgress {
  friendshipId: string
  userId: string
  fullName: string
  emailHint: string
  role: UserRole
  reputationPoints: number
  friendsSince: string
  totalCurriculumSubjects: number
  approvedSubjectsCount: number
  currentSubjectsCount: number
  averageSubjectGrade: number | null
  commonCurrentSubjectsCount: number
  examAttempts: number
  guidesCompleted: number
  averageExamGrade: number
  averageGuidePercentage: number
  currentSubjects: FriendSubjectBadge[]
  approvedSubjects: FriendApprovedSubject[]
  subjectActivity: FriendSubjectActivity[]
  comparison: FriendComparison
}

export type NotificationType = 'FriendRequestReceived' | 'FriendRequestAccepted'

export interface NotificationSummary {
  unreadCount: number
  pendingFriendRequestsCount: number
}

export interface UserNotification {
  id: string
  type: NotificationType
  actorUserId: string | null
  actorFullName: string | null
  referenceId: string | null
  title: string
  message: string
  isRead: boolean
  readAt: string | null
  createdAt: string
  friendRequestStatus: FriendshipStatus | null
}
