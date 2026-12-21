// Sent to POST {apiUrl}/chat
export interface ChatRequest {
  message: string;
  sessionId?: string | null;
}

// Returned by the chatbot API (ASP.NET serializes with camelCase).
export interface ChatResponse {
  reply: string;
  matched: boolean;
  matchedQuestion?: string | null;
  category?: string | null;
  confidence: number;
  source: string;        // "gemini" | "faq" | "fallback"
  sessionId: string;
  resolvedQuestion: string;
}

// A single message rendered in the chat window.
export interface ChatBubble {
  text: string;
  sender: 'user' | 'bot';
  meta?: string;
}
