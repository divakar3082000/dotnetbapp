import { AfterViewChecked, Component, ElementRef, ViewChild } from '@angular/core';
import { ChatService } from '../../services/chat.service';
import { ChatBubble } from '../../models/chat.model';

/**
 * Floating Brownie Bliss assistant. Mounted globally from app.component so it is
 * available on every page. Keeps a per-browser session id in sessionStorage so
 * follow-up questions retain their conversation memory.
 */
@Component({
  selector: 'app-chatbot',
  templateUrl: './chatbot.component.html',
  styleUrls: ['./chatbot.component.css'],
})
export class ChatbotComponent implements AfterViewChecked {
  open = false;
  input = '';
  loading = false;

  messages: ChatBubble[] = [
    {
      sender: 'bot',
      text: 'Hi! 👋 I\'m the Brownie Bliss assistant. Ask me about our brownies, placing an order, order status, payment, delivery, feedback or your account.',
    },
  ];

  private sessionId: string | null = null;

  @ViewChild('scrollAnchor') private scrollAnchor?: ElementRef<HTMLDivElement>;

  constructor(private chatService: ChatService) {
    this.sessionId = sessionStorage.getItem('brownie_chat_session');
  }

  ngAfterViewChecked(): void {
    if (this.open) {
      this.scrollAnchor?.nativeElement.scrollIntoView({ behavior: 'smooth' });
    }
  }

  toggle(): void {
    this.open = !this.open;
  }

  send(): void {
    const text = this.input.trim();
    if (!text || this.loading) {
      return;
    }
    this.messages.push({ sender: 'user', text });
    this.input = '';
    this.loading = true;

    this.chatService.sendMessage({ message: text, sessionId: this.sessionId }).subscribe(
      (res) => {
        this.sessionId = res.sessionId;
        sessionStorage.setItem('brownie_chat_session', res.sessionId);

        const meta = res.matched
          ? `matched: "${res.matchedQuestion}" · ${Math.round(res.confidence * 100)}% · ${res.source}`
          : 'no confident match';
        this.messages.push({ sender: 'bot', text: res.reply, meta });
        this.loading = false;
      },
      (error) => {
        console.error('Chat request failed:', error);
        this.messages.push({
          sender: 'bot',
          text: 'Sorry, something went wrong reaching the server. Please try again.',
        });
        this.loading = false;
      }
    );
  }

  clearConversation(): void {
    const toClear = this.sessionId;
    this.sessionId = null;
    sessionStorage.removeItem('brownie_chat_session');
    this.messages = [
      { sender: 'bot', text: 'Conversation cleared. How can I help you now?' },
    ];
    if (toClear) {
      this.chatService.clearMemory(toClear).subscribe({ error: () => {} });
    }
  }
}
