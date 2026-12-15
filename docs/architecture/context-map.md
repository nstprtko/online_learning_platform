# Lab 3 — Course Enrollment Area

This focused map covers Course Management, Course Catalog, Enrollment, and the external Payment Gateway.

## Stage 1 — Subdomain Classification and Canvas

![Stage 1: context classification and Course Management canvas](<./Lab 3 Stage 1.png>)

## Stage 2 — Context Map

The first image records relationship rationale; the second is the context map diagram.

![Stage 2: relationship rationale](<./stage 2.png>)

![Context map Mermaid diagram](<./mermaid diagram.png>)

## Stage 3 — Payment Gateway ACL

The first image records the port, translator, adapter, error path, and field mappings; the second shows the flow.

![Stage 3: ACL specification](<./stage 3.png>)

Port signature from the diagram:

```csharp
public interface IEnrollmentPaymentGateway
{
    Task<PaymentAttempt> StartPaymentAsync(
        Guid enrollmentId,
        string courseTitle,
        CancellationToken cancellationToken);

    Task<PaymentOutcome> ReadPaymentNotificationAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken);
}
```

![Payment Gateway ACL Mermaid diagram](<./mermaid diagram acl.png>)

## Enrollment implementation boundary

The Enrollment Application owns `IEnrollmentPaymentGateway` and exposes only
application-owned payment types. Provider DTOs, translation, and the facade
belong to Enrollment Infrastructure. The implementation translates the
mappings shown in the Stage 3 diagram; it makes no provider network calls
because endpoint, wire format, and authentication are not specified.
