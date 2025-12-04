using System;
using ChessChallenge.API;

public class MyBot : IChessBot
{
    private bool IsAiWhite;
    private bool initialized = false;
    private const int SEARCH_DEPTH = 4;
    private const int INF = 1000000000;

    public int Evaluate(Board board)
    {
        // Basic piece counts (white - black)
        int whiteValue = board.GetPieceList(PieceType.Pawn, true).Count * 100
                    + board.GetPieceList(PieceType.Bishop, true).Count * 350
                    + board.GetPieceList(PieceType.Knight, true).Count * 300
                    + board.GetPieceList(PieceType.Rook, true).Count * 500
                    + board.GetPieceList(PieceType.Queen, true).Count * 1000;

        int blackValue = board.GetPieceList(PieceType.Pawn, false).Count * 100
                    + board.GetPieceList(PieceType.Bishop, false).Count * 350
                    + board.GetPieceList(PieceType.Knight, false).Count * 300
                    + board.GetPieceList(PieceType.Rook, false).Count * 500
                    + board.GetPieceList(PieceType.Queen, false).Count * 1000;

        int piecesValue = whiteValue - blackValue; // positive = White better

        // Pawn advancement bonus (white forward means higher rank value)
        int pawnBonus = 0;
        foreach (var wp in board.GetPieceList(PieceType.Pawn, true))
        {
            int rank = wp.Square.Rank;          // assume 0..7 with white starting at rank 1 (0)
            int advancement = rank;             // white pawns: bigger rank = advanced
            pawnBonus += advancement * 10;
        }
        foreach (var bp in board.GetPieceList(PieceType.Pawn, false))
        {
            int rank = bp.Square.Rank;
            int advancement = 7 - rank;         // black pawns advance in decreasing rank
            pawnBonus -= advancement * 10;
        }

        // Center distance helper (0..3 scaled => 3 best)
        int CenterDistance(int file, int rank)
        {
            int df = Math.Abs(file - 3);
            int dr = Math.Abs(rank - 3);
            int dist = df + dr;
            int scaled = 3 - dist;
            return scaled & -(scaled > 0 ? 1 : 0); // clamp negative to 0
        }


        int centralisation = 0;

        // weights per piece type
        foreach (var p in board.GetPieceList(PieceType.Pawn, true))
            centralisation += CenterDistance(p.Square.File, p.Square.Rank) * 10;
        foreach (var p in board.GetPieceList(PieceType.Pawn, false))
            centralisation -= CenterDistance(p.Square.File, p.Square.Rank) * 10;

        foreach (var p in board.GetPieceList(PieceType.Knight, true))
            centralisation += CenterDistance(p.Square.File, p.Square.Rank) * 30;
        foreach (var p in board.GetPieceList(PieceType.Knight, false))
            centralisation -= CenterDistance(p.Square.File, p.Square.Rank) * 30;

        foreach (var p in board.GetPieceList(PieceType.Bishop, true))
            centralisation += CenterDistance(p.Square.File, p.Square.Rank) * 20;
        foreach (var p in board.GetPieceList(PieceType.Bishop, false))
            centralisation -= CenterDistance(p.Square.File, p.Square.Rank) * 20;

        foreach (var p in board.GetPieceList(PieceType.Queen, true))
            centralisation += CenterDistance(p.Square.File, p.Square.Rank) * 20;
        foreach (var p in board.GetPieceList(PieceType.Queen, false))
            centralisation -= CenterDistance(p.Square.File, p.Square.Rank) * 20;

        PieceList[] pl = board.GetAllPieceLists();

        int whiteCount =
            pl[1].Count +   // knights
            pl[2].Count +   // bishops
            pl[3].Count +   // rooks
            pl[4].Count +   // queens
            pl[5].Count;    // king

        int blackCount =
            pl[7].Count +   // knights
            pl[8].Count +   // bishops
            pl[9].Count +   // rooks
            pl[10].Count +  // queens
            pl[11].Count;   // king

        int whiteFile = 0, whiteRank = 0;
        int blackFile = 0, blackRank = 0;

        var whiteKingList = board.GetPieceList(PieceType.King, true);
        var blackKingList = board.GetPieceList(PieceType.King, false);
        if (whiteKingList.Count > 0)
        {
            var whiteKingSquare = whiteKingList[0].Square;
            whiteFile = whiteKingSquare.File; // column, 0..7
            whiteRank = whiteKingSquare.Rank; // row, 0..7
        }

        if (blackKingList.Count > 0)
        {
            var blackKingSquare = blackKingList[0].Square;
            blackFile = blackKingSquare.File; // column, 0..7
            blackRank = blackKingSquare.Rank; // row, 0..7
        }

        int WhiteKingEval = 0;
        int blackKingEval = 0;

        if (whiteCount <= 2)
        {
            WhiteKingEval = whiteRank * 20;
        }

        if (blackCount <= 2)
        {
            blackKingEval = (7 - blackRank) * -20;
        }

        if (board.IsInCheckmate())
        {
            if (board.IsWhiteToMove)
                // White is checkmated → black wins
                return -100000;
            else
                // Black is checkmated → white wins
                return 100000;
        }
        if (board.IsDraw())
        {
            return 0;
        }

        return piecesValue + pawnBonus + centralisation + WhiteKingEval - blackKingEval;
    }
    // Negamax with alpha-beta pruning. Returns score from side-TO-MOVE perspective (positive = good for side to move).
    public int NegamaxAlphaBeta(Board board, int depth, int alpha, int beta)
    {
        if (depth == 0 || board.IsInCheckmate() || board.IsInStalemate())
        {
            int color = board.IsWhiteToMove ? 1 : -1;
            return color * Evaluate(board);
        }

        int best = -INF;
        Move[] moves = board.GetLegalMoves();

        foreach (Move move in moves)
        {
            board.MakeMove(move);
            // Standard negamax alpha-beta: negate and swap alpha/beta for the child
            int val = -NegamaxAlphaBeta(board, depth - 1, -beta, -alpha);
            board.UndoMove(move);

            if (val > best) best = val;
            if (val > alpha) alpha = val;
            if (alpha >= beta)
            {
                // Beta cutoff — no need to search further siblings
                break;
            }
        }

        return best;
    }

    public Move Think(Board board, Timer timer)
    {
        if (!initialized)
        {
            IsAiWhite = board.IsWhiteToMove;
            initialized = true;
        }

        Move[] moves = board.GetLegalMoves();
        if (moves.Length == 0) return Move.NullMove;

        Move bestMove = moves[0];
        int bestScore = -INF;

        foreach (Move move in moves)
        {
            board.MakeMove(move);
            // Negate child because NegamaxAlphaBeta returns value for side TO MOVE (opponent here)
            int score = -NegamaxAlphaBeta(board, SEARCH_DEPTH - 1, -INF, INF);
            board.UndoMove(move);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
            }
        }

        return bestMove;
    }
}