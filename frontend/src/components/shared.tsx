import type { ReactNode } from 'react';

export function Panel({ title, children }: { title: string; children: ReactNode }) {
  return <section className="rounded-xl border border-border bg-card p-4 sm:p-5"><h2 className="mb-4 font-semibold">{title}</h2>{children}</section>;
}

export function Table({ headings, rows }: { headings: string[]; rows: { id: number | string; cells: ReactNode[] }[] }) {
  return <div className="overflow-x-auto"><table className="w-full text-left text-sm">
    <thead><tr>{headings.map(heading => <th key={heading} scope="col" className="whitespace-nowrap border-b border-border p-3 text-muted-foreground">{heading}</th>)}</tr></thead>
    <tbody>{rows.length ? rows.map(row => <tr key={row.id}>{row.cells.map((cell, index) => <td key={index} className="border-b border-border p-3">{cell}</td>)}</tr>) : <tr><td colSpan={headings.length} className="p-5 text-muted-foreground">Sin registros.</td></tr>}</tbody>
  </table></div>;
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="grid gap-1.5 text-sm font-medium">{label}{children}</label>;
}

export function Notice({ message }: { message: string }) {
  return message ? <p role="status" className="my-3 rounded-lg border border-border bg-card px-3 py-2 text-sm">{message}</p> : null;
}
