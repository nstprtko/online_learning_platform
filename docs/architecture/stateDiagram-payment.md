# Task 2: Catalog of business invariants, state machine and design pattern

## 1. Lifecycle state machine diagram (Payment aggregate)

```mermaid
stateDiagram-v2
    [*] --> Initiated : InitiatePayment() [valid PaymentCard]
    
    Initiated --> Completed : ProcessPayment() [gateway approval]
    Initiated --> Rejected : ProcessPayment() [gateway decline]
    
    Completed --> RefundPending : RequestRefund() [valid reason & within time limit]
    RefundPending --> Refunded : ConfirmRefund() [bank transfer confirmed]
    
    Rejected --> [*]
    Refunded --> [*]
    Completed --> [*]

    note right of Initiated
        Forbidden in Initiated:
        - RequestRefund() -> throws InvalidStateTransitionException
    end note

    note right of Completed
        Forbidden in Completed:
        - ProcessPayment() -> throws PaymentAlreadyProcessedException
    end note
```
---

## 2. Catalog of business invariants

| Aggregate name | Business rule (Invariant) | Thrown domain exception name |
| :--- | :--- | :--- |
| **Payment** | A payment transaction amount must be strictly greater than zero ($> 0$). | `InvalidPaymentAmountException` |
| **Purchase** | A purchase order cannot reference a student or cart item that does not exist. | `InvalidPurchaseContextException` |
| **QuizAttempt** | A student cannot submit answers for a quiz attempt that has already been finalized/graded. | `QuizAlreadyFinalizedException` |
| **Lesson** | Learning materials can only be uploaded when a lesson is in an active draft state. | `LessonLockedException` |
| **Certificate** | A completion certificate cannot be issued unless all course progress requirements are fully met. | `CertificateEligibilityNotMetException` |

---

## 3. Given–When–Then specification for TDD tests

### Positive scenario 1: Successful payment processing
* **Given:** A `Payment` aggregate is in the `Initiated` state with an amount of 150.00 PLN.
* **When:** The `ProcessPayment` command is invoked with a verified transaction token.
* **Then:** The state successfully transitions to `Completed`, and a `PaymentCompleted` domain event is emitted.

### Positive scenario 2: Valid refund request flow
* **Given:** A `Payment` aggregate is currently in the `Completed` state.
* **When:** The `RequestRefund` command is executed with a valid refund rationale.
* **Then:** The aggregate state updates to `RefundPending`, awaiting confirmation from the external bank.

### Negative scenario 1: Re-processing a completed payment
* **Given:** A `Payment` aggregate is already in the `Completed` state.
* **When:** An automated worker attempts to invoke `ProcessPayment` again.
* **Then:** The aggregate rejects the operation, throwing a `PaymentAlreadyProcessedException`, leaving the state unchanged.

### Negative scenario 2: Premature certificate issuance
* **Given:** A student's learning progress tracker shows missing mandatory lessons.
* **When:** The `IssueCertificate` command is invoked for the student.
* **Then:** The aggregate rejects the command, throwing a `CertificateEligibilityNotMetException`, and no certificate entity is created.

---

## 4. Choosing a design pattern in the domain

The Factory Method pattern is used to initialize the payment safely:

```csharp
public class Payment 
{
    public PaymentId Id { get; private set; }
    public PurchaseId PurchaseId { get; private set; }
    public Money Amount { get; private set; }
    public PaymentCard CardDetails { get; private set; }
    public string Status { get; private set; }

    private Payment() { } 

    public static Payment Create(PaymentId id, PurchaseId purchaseId, Money amount, PaymentCard cardDetails)
    {
        if (amount.Amount <= 0)
            throw new InvalidPaymentAmountException();
            
        return new Payment
        {
            Id = id ?? throw new ArgumentNullException(nameof(id)),
            PurchaseId = purchaseId ?? throw new ArgumentNullException(nameof(purchaseId)),
            Amount = amount ?? throw new ArgumentNullException(nameof(amount)),
            CardDetails = cardDetails ?? throw new ArgumentNullException(nameof(cardDetails)),
            Status = "Initiated"
        };
    }
}
```