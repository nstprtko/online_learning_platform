# Task 1: Subdomain Classification, Context Map, and Anti-Corruption Layer Boundary

## Stage 1: Subdomain classification and Bounded Context Canvas

| Context | Classification | Main Aggregates | Business Justification | Module Microarchitecture |
| :--- | :--- | :--- | :--- | :--- |
| **Assessment** | Core | `QuizAttempt` | Grading fairness, passing thresholds (`PassingScore`), and attempt locking directly drive educational credibility and differentiate the platform. | **Rich Domain Model + Clean Architecture** — Quiz state transitions and finalization rules (`QuizAlreadyFinalizedException`) belong in domain logic testable without a database. |
| **Progress and Certification** | Core | `LearningProgress`, `Certificate` | Verified progress tracking and rule-based certificates are a core value proposition for learners and employers. | **Rich Domain Model + Clean Architecture** — Completion rules and certificate eligibility invariants (`CertificateEligibilityNotMetException`) need aggregate protection. |
| **Learning** | Supporting | `Lesson` | Lesson playback and material uploads are necessary platform features, not a unique market differentiator. | **Transaction Script / Active Record** — Standard CRUD operations and draft upload checks (`LessonLockedException`) do not need a heavy domain model. |
| **Payment** | Generic | `Payment`, `Purchase` | Payment processing and refunds are standard problems solved by external gateways/banks rather than custom payment engines. | **Transaction Script / Thin Model + Port/Adapter** — Focuses on gateway integration, idempotency, and basic status transitions (`Initiated` -> `Completed` / `Rejected`). |

### Bounded context canvas. Core context - Assessment

| Canvas Section | Specification |
| :--- | :--- |
| **Name and purpose** | Runs student quizzes, evaluates answers, stores attempt history, and determines pass/fail outcomes. |
| **Strategic classification** | **Core** — Grading rules and attempt integrity protect assessment validity and differentiate the platform. |
| **Ubiquitous language** | - `QuizAttempt`: Aggregate for a student's quiz session.<br>- `QuizAttemptId`: Strongly typed ID (`Guid`) for a quiz attempt.<br>- `PassingScore`: Value Object (`int Percentage`, 1–100) for the minimum passing score.<br>- `Evaluation`: Scoring submitted answers against `PassingScore`.<br>- `Attempt History`: Record of past quiz attempts and results. |
| **Business rules** | Answers cannot be submitted after a quiz attempt is finalized (`QuizAlreadyFinalizedException`); `PassingScore` must stay between 1 and 100 (`InvalidPassingScoreException`). |
| **Incoming commands & queries** | **Commands:** `OpenQuiz`, `SubmitQuiz`, `EvaluateAnswers`<br>**Queries:** `GetQuizQuestions`, `ReviewQuizResults` |
| **Outgoing events** | `QuizWasOpened`, `QuizWasSubmitted`, `QuizAttemptWasPassed`, `QuizAttemptWasFailed` |
| **Dependencies** | Reads lesson reference (`LessonId`) from `Learning` (`[U]`); publishes `QuizAttemptWasPassed` to `Progress and Certification` (`[D]`). |

---

## Stage 2: Context Map

```mermaid
flowchart LR
    GW["Payment Gateway / Bank"] -- "[U] -> [D] Anti-Corruption Layer" --> PAY["Payment"]
    VID["Video Hosting Service"] -- "[U] -> [D] Conformist" --> LRN["Learning"]
    LRN -- "[U] -> [D] Customer-Supplier" --> ASM["Assessment"]
    LRN -- "[U] -> [D] OHS + Published Language (LessonWasCompleted)" --> PRG["Progress & Certification"]
    ASM -- "[U] -> [D] OHS + Published Language (QuizAttemptWasPassed)" --> PRG
    PRG -- "[U] -> [D] OHS + Published Language" --> MAIL["Email Notification Service"]
    PAY -. "Separate Ways" .- LRN
```

### Relationship rationale

| Relationship (`[U] -> [D]`) | Pattern | Who dictates the model | Reason & main risk |
| :--- | :--- | :--- | :--- |
| `Payment Gateway / Bank` -> `Payment` | Anti-Corruption Layer | External gateway dictates wire fields; `Payment` protects its own model. | Prevents gateway error codes/formats from leaking into `Payment`; risk is maintaining translator/adapter code. |
| `Video Hosting Service` -> `Learning` | Conformist | Video provider dictates its media model. | Simple integration for a Supporting context; risk is external API/version changes. |
| `Learning` -> `Assessment` | Customer–Supplier | `Learning` owns lesson IDs; `Assessment` requests needed metadata. | Same team can negotiate needed fields; risk is schedule/priority mismatch. |
| `Learning` -> `Progress & Certification` | OHS + Published Language | `Learning` publishes `LessonWasCompleted`. | Clean event contract for progress updates; risk is breaking schema changes. |
| `Assessment` -> `Progress & Certification` | OHS + Published Language | `Assessment` publishes `QuizAttemptWasPassed`. | Decouples grading from certificate eligibility; risk is breaking event changes. |
| `Progress & Certification` -> `Email Notification Service` | OHS + Published Language | `Progress & Certification` sends completion/certificate events. | Standard notification contract; risk is payload/version drift. |
| `Payment` <-> `Learning` | Separate Ways | Neither (no integration). | No direct flow needed between them; risk is no shared visibility. |

---

## Stage 3: Anti-Corruption Layer — Payment Gateway

```mermaid
flowchart LR
    Port["IPaymentGatewayPort"] --> Translator["PaymentGatewayTranslator"] --> Adapter["PaymentGatewayAdapter"] --> Gateway["Payment Gateway / Bank"]
    Adapter -- "Error / Decline" --> Translator
    Translator -- "Domain Exception" --> Port
```

### Port signature

```csharp
public interface IPaymentGatewayPort
{
    Task<PaymentResult> ChargeAsync(PaymentId paymentId, Money amount, PaymentCard card, CancellationToken ct = default);
}
```

### Foreign-to-domain mappings

| Foreign field / Code | Domain equivalent | Notes |
| :--- | :--- | :--- |
| `amount_minor` + `currency` | `Money` | Converted to decimal amount and currency (`PLN`), throwing `InvalidPriceException` if invalid. |
| `card_pan` + `brand` | `PaymentCard` | Validated/masked via `PaymentCard` rules (`InvalidCardNumberException` / `UnsupportedCardIssuerException`). |
| `code = "51"` (Declined) | `PaymentGatewayDeclinedException` | Maps gateway decline code to a domain exception instead of raw status codes. |