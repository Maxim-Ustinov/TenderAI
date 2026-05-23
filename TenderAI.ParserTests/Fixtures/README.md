# HTML fixtures

These files are small saved-page fixtures that preserve the zakupki.gov.ru DOM
patterns used by `GoszakupkiParser`: section titles, section values, purchase-object
tables, lot-list tables, and document links.

When a real tender breaks parsing, save its raw HTML here as another fixture and
add a focused assertion in `TenderAI.ParserTests/Program.cs`. The point is not to
mock every field, but to lock the fragile selectors that must keep working:
region, customer, contacts, deadlines, lots/purchase objects, and documents.
