import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "Harmonic Journey · Art Pipeline",
  description: "Private Gemini art pipeline for PaiSho Unity asset slots",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  );
}
