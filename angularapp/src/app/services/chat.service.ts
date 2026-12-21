import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ChatRequest, ChatResponse } from '../models/chat.model';
import { apiUrl } from 'src/apiconfig';

/**
 * Client for the Brownie Bliss AI FAQ chatbot. The chat endpoints are public
 * (no [Authorize]), so no auth token is required. Note: apiUrl already ends
 * with "/api", so the paths below resolve to /api/chat etc.
 */
@Injectable({
  providedIn: 'root',
})
export class ChatService {
  private apiUrl = apiUrl;

  constructor(private http: HttpClient) {}

  /** Send a message; include a sessionId to continue a conversation with memory. */
  sendMessage(request: ChatRequest): Observable<ChatResponse> {
    return this.http.post<ChatResponse>(`${this.apiUrl}/chat`, request);
  }

  /** Forget the short-term memory for a conversation. */
  clearMemory(sessionId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/chat/memory/${sessionId}`);
  }
}
