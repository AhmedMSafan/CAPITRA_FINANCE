# CAPITRA screen standard

Agreed with Ahmed. Every screen is checked against this list **before** it is shown or merged.
`npm run ui:check` (in `web`) checks the lines a branch adds; CI runs it on every pull request.

## Forms and dialogs (Preview 45)
- Every dialog uses `Crm360Dialog`. The form style is on by itself; nothing to switch on.
- A field: label 13px grey `#5b6b7b` above; value 15px `#10223a` in a box `#f7f9fb` with border `#9fb0c3`, 40px high.
- A value shown but not typed: orange badge `fs-val` (`#fff1e6` / `#f6c79f` / `#b4560c`), never a box.
- Groups: coloured title bars (navy, teal, amber, brown).
- Save: orange `#E87722`, on the right. Minimal help text; law references behind a grey `?` HelpTip.
- Long pages: tabs, not long scrolling.

## Lists
- Navy header `#2b4c7e`, white titles, no capitals, zebra rows, amber hover. Pages use `fx fc std` + grid-style.css.

## Colours and type
- Red only for broken or overdue.
- No green, except the OCR scanning line, Book visit and the WhatsApp icon.
- No heavy bold (500/600 at most), no heavy borders, no uppercase headers, no light hard-to-read colours.

## Wording
- "Finance", not "Loan". "Due", never "owed". No misleading names.
- Every text has its Arabic in `arabic.ts`, with no key twice.

## Rules and approvals
- Every rule and approval is an on/off switch with a default.
- The maker never approves their own request; approvals go through the Inbox "Approval tasks" tab.
