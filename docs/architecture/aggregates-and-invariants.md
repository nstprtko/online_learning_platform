# Task 1: Value Object specification

## 1. Strongly typed identifiers

* `PaymentId(Guid Value)`
* `PurchaseId(Guid Value)`
* `LessonId(Guid Value)`
* `QuizAttemptId(Guid Value)`
* `CertificateId(Guid Value)`

## 2. Value objects catalog

| Value object name | Component attributes & types | Hard self-validation rules (Creation time) | Example domain operation (Immutability / New instance) |
| :--- | :--- | :--- | :--- |
| **PaymentCard** | `string Number`<br>`string Issuer` | • `Number` must pass format and Luhn checks (throws `InvalidCardNumberException`)<br>• `Issuer` must be a supported provider (throws `UnsupportedCardIssuerException`) | Immutable record wrapping card details. Formatting/masking returns a masked copy without altering the original instance. |
| **Money** | `decimal Amount`<br>`string Currency` | • `Amount` $\ge 0$ (otherwise throws `InvalidPriceException`)<br>• `Currency` must be a valid 3-letter uppercase code (e.g., PLN, EUR) | `Add(Money other)`: Validates currency matching and returns a new `Money` instance with the summed amount. |
| **Duration** | `int Minutes` | • `Minutes` must be strictly $> 0$ (otherwise throws `InvalidDurationException`) | `Add(Duration other)`: Returns a new `Duration` instance with combined minutes. |
| **PassingScore** | `int Percentage` | • `Percentage` must be between `1` and `100` (otherwise throws `InvalidPassingScoreException`) | `Adjust(int newPercentage)`: Returns a new `PassingScore` instance with the updated threshold. |